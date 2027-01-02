using System;
using PlanetDiscover.Core.VaelMora;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace PlanetDiscover.Presentation.VaelMora
{
    /// <summary>
    /// Portão único de Vael-Mora: <see cref="Enabled"/> é falso em builds de jogador (a menos de <c>-vaelmora</c> ou VAELMORA=1)
    /// e verdadeiro no Editor. Nenhum código da progressão normal carrega a cena; a entrada de dev é
    /// <see cref="TryLaunch"/> (flag de linha de comando, chamada automática no boot) ou o menu do Editor.
    /// </summary>
    public static class VaelMoraFeature
    {
        public const string SceneName = "Scene_VaelMora";
        private static bool? _override;
        private static bool? _cached;

        public static bool Enabled
        {
            get
            {
                if (_override.HasValue) return _override.Value;
                if (VaelMoraFeatureRules.StoryGateOpen) return true; // fase anterior concluída (Nave-Mãe → Vael-Mora)
                if (!_cached.HasValue) _cached = Resolve();
                return _cached.Value;
            }
        }

        /// <summary>Somente testes: força ligado/desligado (null = volta à regra normal).</summary>
        public static void SetOverrideForTests(bool? value) { _override = value; _cached = null; }

        private static bool Resolve()
        {
            string[] args = null; string env = null;
            try { args = System.Environment.GetCommandLineArgs(); } catch (Exception ex) { Debug.LogWarning("[VaelMora] GetCommandLineArgs: " + ex.GetType().Name + ": " + ex.Message); }
            try { env = System.Environment.GetEnvironmentVariable(VaelMoraFeatureRules.EnvVar); } catch (Exception ex) { Debug.LogWarning("[VaelMora] GetEnvironmentVariable: " + ex.GetType().Name + ": " + ex.Message); }
            return VaelMoraFeatureRules.Resolve(Application.isEditor, args, env);
        }

        /// <summary>Entrada de dev: abre a cena se o recurso estiver ligado e a cena estiver no build. Retorna se iniciou a carga.</summary>
        public static bool TryLaunch()
        {
            if (!Enabled) { Debug.LogWarning("[VaelMora] desligado neste build (use -vaelmora ou VAELMORA=1)."); return false; }
            if (SceneManager.GetActiveScene().name == SceneName) return false;
            if (!Application.CanStreamedLevelBeLoaded(SceneName)) { Debug.LogWarning("[VaelMora] cena fora do build: " + SceneName); return false; }
            // tela de loading em vídeo como todas as outras (t546u); fallback síncrono se o host não existir
            if (!PlanetDiscover.Presentation.UI.MapTransitionLoadingController.TransitionToScene(SceneName, VaelMoraIds.LoadingMapId))
                SceneManager.LoadScene(SceneName, LoadSceneMode.Single);
            return true;
        }

        /// <summary>Boot: só com o FLAG explícito na linha de comando (nunca automático só por estar no Editor).</summary>
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void BootFlagLaunch()
        {
            string[] args = null;
            try { args = System.Environment.GetCommandLineArgs(); } catch (Exception ex) { Debug.LogWarning("[VaelMora] BootFlagLaunch GetCommandLineArgs: " + ex.GetType().Name + ": " + ex.Message); }
            if (VaelMoraFeatureRules.HasFlag(args)) TryLaunch();
        }
    }
}
