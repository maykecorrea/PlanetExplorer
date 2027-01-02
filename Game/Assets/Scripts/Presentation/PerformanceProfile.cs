using System;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;

namespace PlanetDiscover.Presentation
{
    /// <summary>
    /// Perfil de desempenho do cliente.
    /// - Limite de fps SEMPRE no menu/UI (60 com GPU, 30 no modo leve) — o vSync não funciona em Xvfb/llvmpipe e o
    ///   render por software saturava todos os núcleos rasterizando centenas de quadros por segundo.
    /// - MODO LEVE (PD_LOWSPEC=1, argumento -pd-lowspec, ou automático quando o renderizador é llvmpipe/softpipe/SwiftShader):
    ///   30 fps, render scale ~0.5, sem sombras, sem pós-processo, sem MSAA/HDR e poucas luzes extras.
    /// Com GPU o modo leve fica desligado e o jogo não muda (só o teto de 60 fps nas telas de menu).
    /// </summary>
    public static class PerformanceProfile
    {
        public const string EnvLowSpec = "PD_LOWSPEC";
        public const string ArgLowSpec = "-pd-lowspec";
        public const int LowSpecFrameRate = 30;
        public const int MenuFrameRateWithGpu = 60;
        public const float LowSpecRenderScale = 0.5f;
        public const int LowSpecMaxExtraLights = 3;

        private static readonly string[] SoftwareRendererMarkers = { "llvmpipe", "softpipe", "swiftshader" };

        private static bool _resolved;
        private static bool _lowSpec;
        private static string _reason = "off";
        private static bool _menuCapActive;

        /// <summary>True quando o modo leve está ativo (env, argumento ou renderizador por software).</summary>
        public static bool IsLowSpec
        {
            get
            {
                // Nunca no Editor parado/EditMode: não pode sujar o asset URP do projeto.
                if (!Application.isPlaying) return false;
                EnsureResolved();
                return _lowSpec;
            }
        }

        public static string LowSpecReason
        {
            get { if (Application.isPlaying) EnsureResolved(); return _reason; }
        }

        /// <summary>True quando o modo leve automático está ativo OU quando o jogador selecionou o perfil DESEMPENHO (Low).</summary>
        public static bool IsReducedQuality =>
            IsLowSpec || (Application.isPlaying && GameSettingsManager.ResolutionTier == GraphicsResolutionTier.Low);

        public static bool MenuCapActive => _menuCapActive;

        public static bool IsSoftwareRenderer(string graphicsDeviceName)
        {
            if (string.IsNullOrEmpty(graphicsDeviceName)) return false;
            for (int i = 0; i < SoftwareRendererMarkers.Length; i++)
            {
                if (graphicsDeviceName.IndexOf(SoftwareRendererMarkers[i], StringComparison.OrdinalIgnoreCase) >= 0)
                    return true;
            }
            return false;
        }

        /// <summary>Decisão pura (testável): devolve true se o modo leve deve ligar e o motivo.</summary>
        public static bool Detect(string envValue, string[] commandLineArgs, string graphicsDeviceName, out string reason)
        {
            if (!string.IsNullOrEmpty(envValue))
            {
                string v = envValue.Trim();
                if (v == "1" || string.Equals(v, "true", StringComparison.OrdinalIgnoreCase))
                {
                    reason = "env PD_LOWSPEC";
                    return true;
                }
            }
            if (commandLineArgs != null)
            {
                for (int i = 0; i < commandLineArgs.Length; i++)
                {
                    if (string.Equals(commandLineArgs[i], ArgLowSpec, StringComparison.OrdinalIgnoreCase))
                    {
                        reason = "argumento -pd-lowspec";
                        return true;
                    }
                }
            }
            if (IsSoftwareRenderer(graphicsDeviceName))
            {
                reason = "renderizador por software (" + graphicsDeviceName + ")";
                return true;
            }
            reason = "off";
            return false;
        }

        /// <summary>Taxa de quadros efetiva (pura, testável). vSyncCount deve ser 0 quando &gt; 0 for devolvido.</summary>
        public static int ComputeTargetFrameRate(bool lowSpec, bool menuCapActive, bool vSyncEnabled, int userTargetFps, out bool useVSync)
        {
            if (lowSpec)
            {
                useVSync = false;
                return LowSpecFrameRate;
            }
            if (menuCapActive)
            {
                useVSync = false;
                return MenuFrameRateWithGpu;
            }
            useVSync = vSyncEnabled;
            return vSyncEnabled ? -1 : userTargetFps;
        }

        private static void EnsureResolved()
        {
            if (_resolved) return;
            _resolved = true;
            string env = null;
            string[] args = null;
            string gpu = null;
            try { env = System.Environment.GetEnvironmentVariable(EnvLowSpec); }
            catch { /* Acesso à variável de ambiente pode falhar em sandboxes; mantém env nulo. */ }
            try { args = System.Environment.GetCommandLineArgs(); }
            catch { /* Argumentos de linha de comando podem ser indisponíveis no host; mantém args nulo. */ }
            try { gpu = SystemInfo.graphicsDeviceName; }
            catch { /* SystemInfo pode falhar fora do runtime Unity (ex.: testes headless); mantém gpu nulo. */ }
            _lowSpec = Detect(env, args, gpu, out _reason);
            if (_lowSpec)
                Debug.Log("[PerformanceProfile] MODO LEVE ativo: " + _reason);
        }

        /// <summary>Ligado nas telas de menu (login, menu principal, criação de herói, prólogo).</summary>
        public static void SetMenuCapActive(bool active)
        {
            if (_menuCapActive == active) return;
            _menuCapActive = active;
            if (Application.isPlaying)
            {
                GameSettingsManager.EnsureLoaded();
                ApplyFrameRate(GameSettingsManager.VSyncEnabled, GameSettingsManager.TargetFrameRate);
            }
        }

        public static void ApplyFrameRate(bool vSyncEnabled, int userTargetFps)
        {
            int fps = ComputeTargetFrameRate(IsLowSpec, _menuCapActive, vSyncEnabled, userTargetFps, out bool vsync);
            QualitySettings.vSyncCount = vsync ? 1 : 0;
            Application.targetFrameRate = fps;
        }

        /// <summary>Ajustes do asset URP em runtime (instância do player; não grava o asset do projeto).</summary>
        public static void ApplyLowSpecUrp(UniversalRenderPipelineAsset urp)
        {
            if (urp == null || !IsLowSpec) return;
            urp.renderScale = LowSpecRenderScale;
            urp.msaaSampleCount = 1;
            urp.supportsHDR = false;
            urp.shadowDistance = 0f;
            urp.maxAdditionalLightsCount = Mathf.Min(urp.maxAdditionalLightsCount, LowSpecMaxExtraLights);
            QualitySettings.shadows = UnityEngine.ShadowQuality.Disable;
            QualitySettings.antiAliasing = 0;
            QualitySettings.pixelLightCount = LowSpecMaxExtraLights;
            QualitySettings.softParticles = false;
            QualitySettings.realtimeReflectionProbes = false;
            QualitySettings.lodBias = Mathf.Min(QualitySettings.lodBias, 0.7f);
        }

        /// <summary>Passada nos objetos da cena: câmeras, volumes e luzes. Barata e idempotente.</summary>
        public static void ApplyLowSpecToScene()
        {
            if (!IsLowSpec) return;

            var cams = UnityEngine.Object.FindObjectsByType<Camera>(FindObjectsSortMode.None);
            for (int i = 0; i < cams.Length; i++)
            {
                var cam = cams[i];
                if (cam == null) continue;
                cam.allowMSAA = false;
                cam.allowHDR = false;
                var data = cam.GetUniversalAdditionalCameraData();
                if (data != null)
                {
                    data.renderPostProcessing = false;
                    data.renderShadows = false;
                    data.antialiasing = AntialiasingMode.None;
                }
            }

            var volumes = UnityEngine.Object.FindObjectsByType<Volume>(FindObjectsSortMode.None);
            for (int i = 0; i < volumes.Length; i++)
            {
                if (volumes[i] != null && volumes[i].enabled) volumes[i].enabled = false;
            }

            LimitLights(cams.Length > 0 ? Camera.main : null);
        }

        private static readonly System.Collections.Generic.List<Light> _extrasBuffer = new System.Collections.Generic.List<Light>(32);

        private static void LimitLights(Camera focus)
        {
            var lights = UnityEngine.Object.FindObjectsByType<Light>(FindObjectsSortMode.None);
            Vector3 center = focus != null ? focus.transform.position : Vector3.zero;
            // Mantém as N luzes não direcionais habilitadas mais próximas; as demais ficam desligadas.
            int kept = 0;
            _extrasBuffer.Clear();
            for (int i = 0; i < lights.Length; i++)
            {
                var l = lights[i];
                if (l == null) continue;
                if (l.shadows != LightShadows.None) l.shadows = LightShadows.None;
                if (l.type != LightType.Directional && l.type != LightType.Rectangle && l.type != LightType.Disc)
                    _extrasBuffer.Add(l);
            }
            _extrasBuffer.Sort((a, b) =>
                (a.transform.position - center).sqrMagnitude.CompareTo((b.transform.position - center).sqrMagnitude));
            for (int i = 0; i < _extrasBuffer.Count; i++)
            {
                var l = _extrasBuffer[i];
                bool keep = kept < LowSpecMaxExtraLights;
                if (keep) kept++;
                if (l.enabled != keep) l.enabled = keep;
            }
            _extrasBuffer.Clear();
        }

        // ---------------------------------------------------------------------------------
        // Bootstrap automático: só cria o componente quando o modo leve está ativo (GPU = custo zero).
        // ---------------------------------------------------------------------------------
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void AutoStart()
        {
            if (!Application.isPlaying) return;
            SceneManager.sceneLoaded -= OnAnySceneLoaded;
            SceneManager.sceneLoaded += OnAnySceneLoaded;
            if (IsLowSpec)
            {
                ApplyFrameRate(true, 120);
                if (GraphicsSettings.currentRenderPipeline is UniversalRenderPipelineAsset urp)
                    ApplyLowSpecUrp(urp);
                var go = new GameObject("PD_LowSpecRuntime");
                go.hideFlags = HideFlags.HideInHierarchy;
                UnityEngine.Object.DontDestroyOnLoad(go);
                go.AddComponent<LowSpecRuntime>();
            }
            else
            {
                // Cobre o 1º quadro antes do painel de login abrir (o painel de login mantém/desliga em seguida).
                if (SceneManager.GetActiveScene().name == "PlanetDiscover") SetMenuCapActive(true);
            }
        }

        // Troca de cena (ex.: Khar-Dûn) nunca herda o teto de menu; o painel de menu religa em Start() se for o caso.
        private static void OnAnySceneLoaded(Scene s, LoadSceneMode m)
        {
            SetMenuCapActive(false);
            if (!IsLowSpec)
                GameSettingsManager.ReapplySceneGraphicsOnLoad();
        }
    }

    /// <summary>Reaplica o modo leve ao carregar cenas e periodicamente (~10 s, sem causar travamentos por FindObjectsByType).</summary>
    public sealed class LowSpecRuntime : MonoBehaviour
    {
        private const float RescanIntervalSeconds = 10f;
        private float _next;

        private void OnEnable()
        {
            SceneManager.sceneLoaded += OnSceneLoaded;
        }

        private void OnDisable()
        {
            SceneManager.sceneLoaded -= OnSceneLoaded;
        }

        private void OnSceneLoaded(Scene s, LoadSceneMode m)
        {
            if (GraphicsSettings.currentRenderPipeline is UniversalRenderPipelineAsset urp)
                PerformanceProfile.ApplyLowSpecUrp(urp);
            PerformanceProfile.ApplyLowSpecToScene();
            _next = Time.unscaledTime + RescanIntervalSeconds;
        }

        private void Update()
        {
            if (Time.unscaledTime < _next) return;
            _next = Time.unscaledTime + RescanIntervalSeconds;
            PerformanceProfile.ApplyLowSpecToScene();
        }
    }
}
