using UnityEngine;

namespace PlanetDiscover.Presentation
{
    /// <summary>
    /// Perfil visual "ENCANTADO" do Planet Discover (referência Ori / Trine, não Diablo-dark).
    /// Fonte única de limites para pós-processamento, luz, ambiente e névoa:
    /// - Bloom só no que é emissivo HDR (magia, skills, loot, cristais): limiar alto e intensidade contida.
    /// - Cor rica mas harmoniosa: saturação/contraste moderados, sem split toning ou lift/gamma/gain forçados.
    /// - Vinheta sutil (≤ 0,20), sem aberração cromática / grão / distorção de lente.
    /// - Luz-chave quente e suave, sombras macias (força 0,55–0,75), ambiente colorido que nunca vira preto.
    /// - Névoa leve tingida por área; caverna = mágica (ciano/violeta), não breu.
    /// Todo código que empurra valores de pós/luz passa por aqui (KharDunZoneAtmosphere, KharDunLightingDirector,
    /// HD2DEnvironmentController, Vael Mora, Sonho). O controle de Bloom das Configurações continua multiplicando por cima.
    /// </summary>
    public static class EnchantedLookRules
    {
        // ---------------------------------------------------------------- Bloom (antes da escala das Configurações)
        public const float BloomThresholdMin = 1.10f;
        public const float BloomIntensityMax = 0.30f;
        public const float BloomScatterMin = 0.30f;
        public const float BloomScatterMax = 0.60f;
        /// <summary>Bloom de clímax de boss: pode subir um pouco, nunca acima disto.</summary>
        public const float BossBloomIntensityMax = 0.38f;

        // ---------------------------------------------------------------- Color grading
        public const float SaturationMin = -6f, SaturationMax = 8f;
        public const float ContrastMin = -4f, ContrastMax = 8f;
        public const float PostExposureMin = -0.10f, PostExposureMax = 0.15f;
        public const float VignetteMax = 0.20f;
        /// <summary>Quanto do Split Toning pedido sobrevive (0 = neutro, 1 = original).</summary>
        public const float SplitToningStrength = 0.35f;
        /// <summary>Quanto do Lift/Gamma/Gain pedido sobrevive.</summary>
        public const float LiftGammaGainStrength = 0.5f;
        /// <summary>Aberração cromática máxima (só o Sonho usa, e bem leve).</summary>
        public const float ChromaticAberrationMax = 0.04f;

        // ---------------------------------------------------------------- Luz / ambiente / névoa
        public const float ShadowStrengthMin = 0.55f, ShadowStrengthMax = 0.75f;
        public const float WarmKeyAmount = 0.30f;
        public static readonly Color WarmKeyTint = new Color(1.00f, 0.93f, 0.82f, 1f);
        /// <summary>Luminância mínima do ambiente Trilight (céu/equador); chão = metade.</summary>
        public const float AmbientMinLuminance = 0.10f;
        public const float FogDensityMax = 0.012f;
        /// <summary>Luzes de ambiente "acento" sempre ligadas (neon da caverna etc.): escala e profundidade do pulso.</summary>
        public const float EnvironmentAccentLightScale = 0.55f;
        public const float AccentPulseDepthScale = 0.5f;

        // ---------------------------------------------------------------- Caverna mágica (ciano/violeta, nunca preta)
        public static readonly Color CaveSunColor = new Color(0.62f, 0.66f, 0.86f, 1f);
        public const float CaveSunIntensity = 0.62f;
        public static readonly Color CaveAmbientSky = new Color(0.20f, 0.22f, 0.36f, 1f);
        public static readonly Color CaveAmbientEquator = new Color(0.13f, 0.15f, 0.25f, 1f);
        public static readonly Color CaveAmbientGround = new Color(0.07f, 0.08f, 0.12f, 1f);
        public static readonly Color CaveFog = new Color(0.09f, 0.11f, 0.20f, 1f);
        public const float CaveFogDensity = 0.010f;
        public static readonly Color CaveColorFilter = new Color(0.95f, 0.97f, 1.00f, 1f);
        public static readonly Color CaveVignetteColor = new Color(0.03f, 0.02f, 0.07f, 1f);
        public const float CavePostExposure = -0.04f;
        public const float CaveSaturation = 4f;
        public const float CaveContrast = 8f;
        public const float CaveVignette = 0.20f;
        public const float CaveBloomThreshold = 1.15f;
        public const float CaveBloomIntensity = 0.30f;
        public const float CaveBloomScatter = 0.55f;

        // ---------------------------------------------------------------- Céu aberto (planetas normais)
        public const float OpenPostExposure = 0.02f;
        public const float OpenSaturation = 4f;
        public const float OpenContrast = 6f;
        public const float OpenVignette = 0.12f;
        public const float OpenBloomThreshold = 1.40f;
        public const float OpenBloomIntensity = 0.24f;
        public const float OpenBloomScatter = 0.44f;
        public const float OpenShadowStrength = 0.68f;

        // ---------------------------------------------------------------- Magia que DEVE brilhar (acima do limiar 1,10)
        /// <summary>Luminância HDR mínima de magia/skill/loot/cristal para florescer com folga acima do limiar do Bloom.</summary>
        public const float MagicLuminanceMin = 1.40f;
        /// <summary>Alvo quando é preciso subir (um pouco acima do mínimo, para o pulso não cair abaixo do limiar).</summary>
        public const float MagicLuminanceTarget = 1.55f;
        /// <summary>Abaixo disto o emissivo é intencionalmente escuro/apagado (fumaça, sombra, desligado): não mexe.</summary>
        public const float MagicLuminanceIgnoreBelow = 0.05f;
        /// <summary>Média do padrão de energia dos shaders VFX (0,55 + 0,75 × padrão ≈ 0,9).</summary>
        public const float VfxPatternAverage = 0.9f;
        /// <summary>Teto do _EmissionPower dos shaders VFX (Range 0,5–8).</summary>
        public const float VfxEmissionPowerMax = 8f;
        /// <summary>Luminância somada mínima do núcleo de um feixe aditivo (loot Raro+) para o feixe florescer.</summary>
        public const float AdditiveBeamAddedLuminance = 0.9f;
        /// <summary>Luzes de ambiente sempre ligadas (lanternas/cristais/fogo do cenário, luz do coração dos monstros de brasa): −40%.</summary>
        public const float EnvironmentLightScale = 0.6f;

        public static readonly Color SplitNeutral = new Color(0.5f, 0.5f, 0.5f, 1f);
        public static readonly Vector4 LggNeutral = new Vector4(1f, 1f, 1f, 0f);

        public static float BloomThreshold(float v) => Mathf.Max(v, BloomThresholdMin);
        public static float BloomIntensity(float v) => Mathf.Clamp(v, 0f, BloomIntensityMax);
        public static float BossBloomIntensity(float v) => Mathf.Clamp(v, 0f, BossBloomIntensityMax);
        public static float BloomScatter(float v) => Mathf.Clamp(v, BloomScatterMin, BloomScatterMax);
        public static float Saturation(float v) => Mathf.Clamp(v, SaturationMin, SaturationMax);
        public static float Contrast(float v) => Mathf.Clamp(v, ContrastMin, ContrastMax);
        public static float PostExposure(float v) => Mathf.Clamp(v, PostExposureMin, PostExposureMax);
        public static float Vignette(float v) => Mathf.Clamp(v, 0f, VignetteMax);
        public static float ShadowStrength(float v) => Mathf.Clamp(v, ShadowStrengthMin, ShadowStrengthMax);
        public static float FogDensity(float v) => Mathf.Clamp(v, 0f, FogDensityMax);
        public static float ChromaticAberration(float v) => Mathf.Clamp(v, 0f, ChromaticAberrationMax);

        public static Color SplitTone(Color c)
        {
            var r = Color.Lerp(SplitNeutral, c, SplitToningStrength);
            r.a = 1f;
            return r;
        }

        public static Vector4 LiftGammaGain(Vector4 v) => Vector4.Lerp(LggNeutral, v, LiftGammaGainStrength);

        /// <summary>Puxa a luz-chave para o quente suave (sem mudar a identidade de cor da área).</summary>
        public static Color WarmKey(Color c)
        {
            var warm = new Color(c.r * WarmKeyTint.r, c.g * WarmKeyTint.g, c.b * WarmKeyTint.b, c.a);
            float lum = Luminance(c);
            float wl = Mathf.Max(1e-4f, Luminance(warm));
            warm *= lum / wl; // mantém a energia, só muda o tom
            warm.a = c.a;
            return Color.Lerp(c, warm, WarmKeyAmount);
        }

        public static float Luminance(Color c) => 0.2126f * c.r + 0.7152f * c.g + 0.0722f * c.b;

        /// <summary>Garante luminância mínima mantendo o matiz; se for quase preto, usa o matiz de <paramref name="fallbackHue"/>.</summary>
        public static Color AmbientFloor(Color c, Color fallbackHue, float minLum)
        {
            float lum = Luminance(c);
            if (lum >= minLum) return c;
            Color hue = lum > 0.01f ? c : fallbackHue;
            float hl = Mathf.Max(1e-4f, Luminance(hue));
            Color lifted = hue * (minLum / hl);
            lifted.a = 1f;
            return lifted;
        }

        /// <summary>Cor emissiva HDR de magia: garante luminância ≥ 1,40 (sobe para 1,55 mantendo o matiz). Escuro/apagado fica como está.</summary>
        public static Color MagicEmission(Color c)
        {
            float lum = Luminance(c);
            if (lum < MagicLuminanceIgnoreBelow || lum >= MagicLuminanceMin) return c;
            float k = Mathf.Min(MagicLuminanceTarget / lum, 6f);
            return new Color(c.r * k, c.g * k, c.b * k, c.a);
        }

        /// <summary>_EmissionPower dos shaders VFX (cor × padrão × potência): sobe a potência até a magia florescer, sem passar de 8.</summary>
        public static float MagicEmissionPower(Color color, float power)
        {
            if (power <= 0.01f) return power;
            float lum = Luminance(color);
            if (lum < MagicLuminanceIgnoreBelow) return power;
            float effective = lum * VfxPatternAverage * power;
            if (effective >= MagicLuminanceMin) return power;
            float need = MagicLuminanceTarget / (lum * VfxPatternAverage);
            return Mathf.Min(Mathf.Max(power, need), Mathf.Max(power, VfxEmissionPowerMax));
        }

        /// <summary>Cor de feixe aditivo (SrcAlpha, One): sobe o RGB até o núcleo somar <see cref="AdditiveBeamAddedLuminance"/> (alfa intacto).</summary>
        public static Color MagicAdditive(Color c, float alpha)
        {
            float lum = Luminance(c);
            if (lum < MagicLuminanceIgnoreBelow || alpha <= 0.001f) return c;
            float added = lum * alpha;
            if (added >= AdditiveBeamAddedLuminance) return c;
            float k = Mathf.Min(AdditiveBeamAddedLuminance / added, 12f);
            return new Color(c.r * k, c.g * k, c.b * k, alpha);
        }

        /// <summary>Intensidade de luz de acento do cenário: escala global e pulso mais calmo (wave ≈ 1 ± x).</summary>
        public static float AccentLight(float baseIntensity, float wave)
            => baseIntensity * EnvironmentAccentLightScale * (1f + (wave - 1f) * AccentPulseDepthScale);

        /// <summary>Doma uma chave de clima de zona (Khar-Dûn A/B/C, Koor): vale para cenas salvas e ajustes de runtime.</summary>
        public static KharDunAtmosphereKey Tame(KharDunAtmosphereKey k)
        {
            k.SunColor = WarmKey(k.SunColor);
            k.SunShadowStrength = ShadowStrength(k.SunShadowStrength);
            k.AmbientSky = AmbientFloor(k.AmbientSky, CaveAmbientSky, AmbientMinLuminance);
            k.AmbientEquator = AmbientFloor(k.AmbientEquator, CaveAmbientEquator, AmbientMinLuminance * 0.8f);
            k.AmbientGround = AmbientFloor(k.AmbientGround, CaveAmbientGround, AmbientMinLuminance * 0.5f);
            k.FogDensity = FogDensity(k.FogDensity);
            k.PostExposure = PostExposure(k.PostExposure);
            k.Saturation = Saturation(k.Saturation);
            k.Contrast = Contrast(k.Contrast);
            k.Vignette = Vignette(k.Vignette);
            k.ColorFilter = Color.Lerp(Color.white, k.ColorFilter, 0.5f);
            if (k.GradeEnabled)
            {
                k.SplitShadows = SplitTone(k.SplitShadows);
                k.SplitHighlights = SplitTone(k.SplitHighlights);
                k.SplitBalance = Mathf.Clamp(k.SplitBalance, -10f, 10f);
                k.Lift = LiftGammaGain(k.Lift);
                k.Gamma = LiftGammaGain(k.Gamma);
                k.Gain = LiftGammaGain(k.Gain);
            }
            return k;
        }

        /// <summary>Doma uma chave de bloom por zona do KharDunLightingDirector.</summary>
        public static KharDunLightingProfile.PostKey Tame(KharDunLightingProfile.PostKey k)
        {
            k.BloomThreshold = BloomThreshold(k.BloomThreshold);
            k.BloomIntensity = BloomIntensity(k.BloomIntensity);
            k.BloomScatter = BloomScatter(k.BloomScatter);
            k.BloomTint = Color.Lerp(Color.white, k.BloomTint, 0.5f);
            return k;
        }
    }
}
