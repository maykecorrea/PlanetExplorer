using System.Collections;
using System.Diagnostics;
using PlanetDiscover.Backend;
using UnityEngine;

namespace PlanetDiscover.Presentation.Loading
{
    /// <summary>
    /// Aquecimentos feitos ENQUANTO a tela de loading roda (antes de ativar a cena nova), cada um fatiado por frames
    /// com orçamento para não congelar o vídeo:
    /// - fonte dos rótulos do sonho (LegacyRuntime 48) e da HUD do sonho: rasteriza os glifos usados (t562u);
    /// - assets do spawn do herói (modelo, texturas PBR, clips do perfil, arma) via LoadAsync, para o spawn da cena
    ///   seguinte (síncrono ou fatiado) virar acerto de cache.
    /// </summary>
    public static class LoadingWarmup
    {
        public const string LabelFontName = "LegacyRuntime.ttf";
        public const int LabelFontSize = 48;
        /// <summary>Glifos dos rótulos dos portais/regiões do sonho.</summary>
        public const string LabelGlyphs = "ABCDEFGHIJKLMNOPQRSTUVWXYZÁÂÃÉÊÍÓÔÕÚÇabcdefghijklmnopqrstuvwxyzáâãéêíóôõúç ·-";
        /// <summary>Glifos da HUD do sonho (fase, botão Acordar, falas e dicas).</summary>
        public const string HudGlyphs = LabelGlyphs + "0123456789.,:;!?()'\"/%+…—";
        // (tamanho, estilo) usados pela HUD do sonho (DreamHud.MakeText)
        private static readonly (int size, FontStyle style)[] HudStyles =
        {
            (30, FontStyle.Bold), (24, FontStyle.Bold), (30, FontStyle.Italic), (26, FontStyle.Bold)
        };

        public static bool FontWarm { get; private set; }
        public static string LastFontReport { get; private set; } = "";
        public static double LastFontMaxCallMs { get; private set; }
        public static string LastHeroReport { get; private set; } = "";

        private static Font _font;
        public static Font LabelFont => _font != null ? _font : (_font = Resources.GetBuiltinResource<Font>(LabelFontName));

        /// <summary>Pede os glifos do rótulo e da HUD um a um, cedendo o frame quando passa de <paramref name="budgetMs"/>.</summary>
        public static IEnumerator WarmDreamFont(double budgetMs = 4.0)
        {
            var total = Stopwatch.StartNew(); var frame = Stopwatch.StartNew(); var call = new Stopwatch();
            double maxCall = 0, maxFrame = 0; int calls = 0, frames = 1, rebuilds = 0;
            System.Action<Font> onRebuilt = f => { if (f == _font) rebuilds++; };
            Font.textureRebuilt += onRebuilt;
            try
            {
                call.Restart();
                var font = LabelFont;
                maxCall = call.Elapsed.TotalMilliseconds;
                if (font == null) yield break;
                for (int pass = 0; pass <= HudStyles.Length; pass++)
                {
                    string glyphs = pass == 0 ? LabelGlyphs : HudGlyphs;
                    int size = pass == 0 ? LabelFontSize : HudStyles[pass - 1].size;
                    var style = pass == 0 ? FontStyle.Normal : HudStyles[pass - 1].style;
                    for (int i = 0; i < glyphs.Length; i++)
                    {
                        call.Restart();
                        font.RequestCharactersInTexture(glyphs[i].ToString(), size, style);
                        double ms = call.Elapsed.TotalMilliseconds; calls++;
                        if (ms > maxCall) maxCall = ms;
                        if (frame.Elapsed.TotalMilliseconds >= budgetMs)
                        {
                            maxFrame = System.Math.Max(maxFrame, frame.Elapsed.TotalMilliseconds);
                            total.Stop(); yield return null; total.Start(); frame.Restart(); frames++;
                        }
                    }
                }
                maxFrame = System.Math.Max(maxFrame, frame.Elapsed.TotalMilliseconds);
                FontWarm = true;
                LastFontMaxCallMs = maxCall;
                LastFontReport = $"[FontWarm] trabalho={total.Elapsed.TotalMilliseconds:0.0}ms frames={frames} chamadas={calls} maior_chamada={maxCall:0.0}ms maior_frame={maxFrame:0.0}ms rebuilds_atlas={rebuilds} atlas={(font.material != null && font.material.mainTexture != null ? font.material.mainTexture.width + "x" + font.material.mainTexture.height : "-")}";
                UnityEngine.Debug.Log(LastFontReport);
            }
            finally { Font.textureRebuilt -= onRebuilt; }
        }

        /// <summary>Pré-carrega (LoadAsync) o que o próximo spawn do herói vai pedir.</summary>
        public static IEnumerator WarmHeroSpawn(GameSession session)
        {
            var sw = Stopwatch.StartNew();
            var p = HeroRuntimeSpawnAndLocomotion.PrewarmSpawnAssets(session);
            while (p.MoveNext()) yield return p.Current;
            LastHeroReport = $"[HeroWarm] parede={sw.Elapsed.TotalMilliseconds:0}ms {HeroRuntimeSpawnAndLocomotion.LastPrewarmReport}";
            UnityEngine.Debug.Log(LastHeroReport);
        }

        /// <summary>Roda os aquecimentos em sequência (um de cada vez, cada um fatiado). <see cref="Done"/> ao terminar.</summary>
        public sealed class Handle { public bool Done; }

        private static bool _uiIconsRunning;
        public static string LastUiIconsReport { get; private set; } = "";

        /// <summary>
        /// Ícones procedurais do HUD (CosmicNeonIcons, ~1,1 s de CPU no editor de uma vez no HudShortcutsMenu.Install):
        /// rasterizados em segundo plano a partir do 1º loading — 6 ms/frame sob o loading, 1,5 ms/frame fora dele —
        /// até acabar. Não segura a ativação.
        /// </summary>
        public static void BeginUiIconWarm(MonoBehaviour host)
        {
            if (_uiIconsRunning || host == null || !Application.isPlaying || UI.CosmicNeonIcons.AllWarm) return;
            _uiIconsRunning = true;
            host.StartCoroutine(UiIconWarmRoutine());
        }

        private static IEnumerator UiIconWarmRoutine()
        {
            var sw = System.Diagnostics.Stopwatch.StartNew(); int frames = 0;
            double budget = 6.0;
            var it = UI.CosmicNeonIcons.WarmAllSliced(() => budget);
            try
            {
                while (true)
                {
                    budget = UI.MapTransitionLoadingController.IsAnyTransitioning ? 6.0 : 1.5;
                    if (!SafeMoveNext(it)) break;
                    frames++;
                    yield return null;
                }
            }
            finally { _uiIconsRunning = false; }
            LastUiIconsReport = $"[UiIconWarm] frames={frames} parede={sw.Elapsed.TotalMilliseconds:0}ms";
            UnityEngine.Debug.Log(LastUiIconsReport);
        }

        public static Handle Begin(MonoBehaviour host, GameSession session, bool warmFont = true, bool warmHero = true)
        {
            var h = new Handle();
            if (host == null || !Application.isPlaying) { h.Done = true; return h; }
            BeginUiIconWarm(host);
            host.StartCoroutine(Run(h, session, warmFont, warmHero));
            return h;
        }

        private static IEnumerator Run(Handle h, GameSession session, bool warmFont, bool warmHero)
        {
            // os dois em paralelo: o do herói quase só espera I/O; o da fonte é CPU em fatias de ≤ 4 ms
            var font = warmFont ? WarmDreamFont() : null;
            var hero = warmHero ? WarmHeroSpawn(session) : null;
            try
            {
                while (true)
                {
                    bool f = font != null && SafeMoveNext(font); if (!f) font = null;
                    bool hr = hero != null && SafeMoveNext(hero); if (!hr) hero = null;
                    if (font == null && hero == null) break;
                    yield return null;
                }
            }
            finally { h.Done = true; }
        }

        private static bool SafeMoveNext(IEnumerator it)
        {
            try { return it.MoveNext(); }
            catch (System.Exception e) { UnityEngine.Debug.LogWarning("[LoadingWarmup] " + e.Message); return false; }
        }
    }
}
