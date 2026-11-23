using PlanetDiscover.Core.TimeEvents;
using PlanetDiscover.Core.World;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace PlanetDiscover.Presentation
{
    /// <summary>
    /// Controla iluminação solar/lunar 24h conectada ao tempo do mundo real e pós-processamento URP:
    /// - Ciclo de 24h contínuo com Alvorada, Dia Planetário, Crepúsculo e Noite Planetária
    /// - Bloom para realçar os cristais ciano/magenta e detalhes neon das construções durante a noite
    /// - Tonemapping ACES, Depth of Field tipo diorama/maquete e cores dinâmicas por bioma.
    /// </summary>
    public class HD2DEnvironmentController : MonoBehaviour
    {
        public Light SunLight;
        public Volume GlobalVolume;

        private DepthOfField _dof;
        private Bloom _bloom;
        private ColorAdjustments _colorAdj;

        public void EnsureSetup()
        {
            if (SunLight == null)
            {
                SunLight = FindFirstObjectByType<Light>();
                if (SunLight == null)
                {
                    var lightGo = new GameObject("Directional Sun");
                    SunLight = lightGo.AddComponent<Light>();
                    SunLight.type = LightType.Directional;
                }
            }

            SunLight.shadows = LightShadows.Soft;
            SunLight.shadowStrength = 0.72f;

            if (GlobalVolume == null)
            {
                GlobalVolume = FindFirstObjectByType<Volume>();
                if (GlobalVolume == null)
                {
                    var volGo = new GameObject("HD2D_PostProcessVolume");
                    GlobalVolume = volGo.AddComponent<Volume>();
                    GlobalVolume.isGlobal = true;
                }
            }

            if (GlobalVolume.profile == null)
                GlobalVolume.profile = ScriptableObject.CreateInstance<VolumeProfile>();

            var profile = GlobalVolume.profile;
            if (!profile.TryGet(out Tonemapping tm)) tm = profile.Add<Tonemapping>(true);
            tm.active = true;
            tm.mode.Override(TonemappingMode.ACES);

            if (!profile.TryGet(out _bloom)) _bloom = profile.Add<Bloom>(true);
            _bloom.active = true;
            // Calibracao HDR AAA (ACES + Bloom): cenario PBR fica nitido enquanto VFX HDR (>2.0) brilham cinematograficamente!
            _bloom.threshold.Override(1.05f);
            _bloom.intensity.Override(0.42f);
            _bloom.scatter.Override(0.58f);

            // Desativa o Gaussian DoF que desfocava as construções e árvores ao fundo (visual AAA ultra-nítido!)
            if (!profile.TryGet(out _dof)) _dof = profile.Add<DepthOfField>(true);
            _dof.active = false;

            if (!profile.TryGet(out _colorAdj)) _colorAdj = profile.Add<ColorAdjustments>(true);
            _colorAdj.active = true;
            _colorAdj.saturation.Override(16f);
            _colorAdj.contrast.Override(12f);

            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.ExponentialSquared;
            RenderSettings.fogDensity = 0.014f;
        }

        public void UpdateAtmosphere(float normalizedDayTime, PlanetBiome biome, bool isStarMap, bool isEclipse, bool isWhiteboxSandbox = false)
        {
            if (SunLight == null) return;

            if (isWhiteboxSandbox)
            {
                SunLight.transform.rotation = Quaternion.Euler(48f, -32f, 0f);
                SunLight.color = new Color(1.0f, 0.99f, 0.97f);
                SunLight.intensity = 1.65f;
                RenderSettings.ambientLight = new Color(0.76f, 0.80f, 0.86f);
                RenderSettings.ambientSkyColor = new Color(0.92f, 0.95f, 0.99f);
                RenderSettings.ambientEquatorColor = new Color(0.84f, 0.87f, 0.92f);
                RenderSettings.ambientGroundColor = new Color(0.78f, 0.81f, 0.85f);
                RenderSettings.fogColor = new Color(0.93f, 0.95f, 0.98f);
                RenderSettings.fogDensity = 0.004f;
                if (_dof != null) _dof.active = false;
                if (Camera.main != null)
                {
                    Camera.main.clearFlags = CameraClearFlags.SolidColor;
                    Camera.main.backgroundColor = new Color(0.93f, 0.95f, 0.98f);
                }
                return;
            }

            if (isStarMap)
            {
                SunLight.transform.rotation = Quaternion.Euler(35f, 120f, 0f);
                SunLight.color = new Color(0.82f, 0.90f, 1.0f);
                SunLight.intensity = 1.25f;
                RenderSettings.ambientLight = new Color(0.16f, 0.20f, 0.34f);
                if (_dof != null) _dof.active = false;
                if (Camera.main != null) Camera.main.backgroundColor = new Color(0.02f, 0.03f, 0.08f);
                return;
            }

            if (_dof != null) _dof.active = false;

            PlanetaryDayPhase phase = GalacticClock.GetPhaseForNormalizedTime(normalizedDayTime);
            float hours24 = ((normalizedDayTime % 1f) + 1f) % 1f * 24f;

            // Arco solar/lunar 24h: durante o dia (06h..18h) o sol cruza o céu; à noite a lua ilumina em ângulo suave
            float sunPitch;
            float sunYaw;
            if (hours24 >= 6f && hours24 <= 18f)
            {
                float dayT = (hours24 - 6f) / 12f; // 0..1
                sunPitch = Mathf.Lerp(22f, 65f, Mathf.Sin(dayT * Mathf.PI));
                sunYaw = Mathf.Lerp(-35f, 65f, dayT);
            }
            else
            {
                float nightHours = hours24 < 6f ? hours24 + 6f : hours24 - 18f; // 0..12
                float nightT = nightHours / 12f;
                sunPitch = Mathf.Lerp(28f, 52f, Mathf.Sin(nightT * Mathf.PI));
                sunYaw = Mathf.Lerp(120f, 210f, nightT);
            }
            SunLight.transform.rotation = Quaternion.Euler(sunPitch, sunYaw, 0f);

            Color dayTint = new Color(1.0f, 0.95f, 0.85f);
            Color skyBg = new Color(0.36f, 0.62f, 0.90f);

            if (biome == PlanetBiome.Volcanic)
            {
                dayTint = new Color(1.0f, 0.68f, 0.48f);
                skyBg = new Color(0.24f, 0.10f, 0.08f);
            }
            else if (biome == PlanetBiome.Crystalline)
            {
                dayTint = new Color(0.78f, 0.92f, 1.0f);
                skyBg = new Color(0.14f, 0.20f, 0.42f);
            }
            else if (biome == PlanetBiome.Arid)
            {
                dayTint = new Color(1.0f, 0.88f, 0.66f);
                skyBg = new Color(0.68f, 0.54f, 0.36f);
            }

            if (isEclipse)
            {
                SunLight.color = new Color(0.65f, 0.45f, 0.95f);
                SunLight.intensity = 0.78f;
                RenderSettings.ambientSkyColor = new Color(0.32f, 0.24f, 0.48f);
                RenderSettings.ambientEquatorColor = new Color(0.22f, 0.16f, 0.34f);
                RenderSettings.ambientGroundColor = new Color(0.10f, 0.08f, 0.16f);
                skyBg = new Color(0.10f, 0.06f, 0.18f);
                if (_bloom != null) _bloom.intensity.Override(0.56f);
            }
            else if (phase == PlanetaryDayPhase.Night)
            {
                SunLight.color = new Color(0.56f, 0.74f, 1.00f);
                SunLight.intensity = 0.82f;
                RenderSettings.ambientSkyColor = new Color(0.24f, 0.34f, 0.56f);
                RenderSettings.ambientEquatorColor = new Color(0.16f, 0.24f, 0.38f);
                RenderSettings.ambientGroundColor = new Color(0.08f, 0.10f, 0.16f);
                skyBg = Color.Lerp(skyBg, new Color(0.06f, 0.11f, 0.24f), 0.78f);
                if (_bloom != null) _bloom.intensity.Override(0.54f);
            }
            else if (phase == PlanetaryDayPhase.Dawn || phase == PlanetaryDayPhase.Dusk)
            {
                Color goldenTint = phase == PlanetaryDayPhase.Dawn
                    ? new Color(1.0f, 0.80f, 0.60f)
                    : new Color(1.0f, 0.66f, 0.48f);
                SunLight.color = Color.Lerp(dayTint, goldenTint, 0.60f);
                SunLight.intensity = 1.25f;
                RenderSettings.ambientSkyColor = Color.Lerp(goldenTint, new Color(0.55f, 0.72f, 0.96f), 0.35f) * 0.62f;
                RenderSettings.ambientEquatorColor = goldenTint * 0.46f;
                RenderSettings.ambientGroundColor = new Color(0.18f, 0.14f, 0.12f);
                skyBg = Color.Lerp(skyBg, new Color(0.45f, 0.32f, 0.52f), 0.42f);
                if (_bloom != null) _bloom.intensity.Override(0.46f);
            }
            else
            {
                // Dia Planetário pleno AAA com contraste metálico rico para Titânio e Ouro + Bloom HDR nos VFX!
                SunLight.color = dayTint;
                SunLight.intensity = 1.55f;
                RenderSettings.ambientSkyColor = new Color(0.48f, 0.68f, 0.94f);
                RenderSettings.ambientEquatorColor = new Color(0.42f, 0.48f, 0.52f);
                RenderSettings.ambientGroundColor = new Color(0.18f, 0.22f, 0.16f);
                if (_bloom != null) _bloom.intensity.Override(0.42f);
            }

            RenderSettings.fog = true;
            RenderSettings.fogColor = skyBg;
            RenderSettings.fogDensity = phase == PlanetaryDayPhase.Night ? 0.012f : 0.009f;

            if (Camera.main != null)
            {
                Camera.main.clearFlags = CameraClearFlags.SolidColor;
                Camera.main.backgroundColor = skyBg;
            }
        }
    }
}
