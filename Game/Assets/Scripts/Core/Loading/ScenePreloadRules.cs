using System;
using System.Collections.Generic;

namespace PlanetDiscover.Core.Loading
{
    /// <summary>Uma transição possível perto do herói (entrada da caverna, portal, fogueira do Rest…).</summary>
    public struct PreloadCandidate
    {
        public string Id;
        public string SceneName;
        public string MapId;
        public float Distance;
        public float StartRadius;
        /// <summary>False quando a transição ainda não abriria (portal fechado, caverna trancada…).</summary>
        public bool Available;
        /// <summary>Herói se aproximando (distância caindo) — evita pré-carregar quem só passa de raspão.</summary>
        public bool Approaching;
        /// <summary>Permite LoadSceneAsync preditivo (senão só prepara o vídeo).</summary>
        public bool AllowSceneLoad;
    }

    public enum PreloadRequestResolution
    {
        /// <summary>Nada parqueado: carrega normalmente.</summary>
        LoadFresh = 0,
        /// <summary>A cena pedida já está parqueada a 90%: só ativa (instantâneo).</summary>
        UseParked = 1,
        /// <summary>Parqueada é outra cena: ativa sob a tela de loading com init suprimido e carrega a certa.</summary>
        DiscardParkedThenLoad = 2
    }

    /// <summary>Medidor de frame em janela deslizante (média e pior frame) — puro, alimentado pelo diretor.</summary>
    public sealed class FrameTimeWindow
    {
        private readonly float[] _ms;
        private int _count, _head;
        public FrameTimeWindow(int size = 60) { _ms = new float[Math.Max(4, size)]; }
        public int Count => _count;
        public void Push(float frameMs)
        {
            _ms[_head] = frameMs; _head = (_head + 1) % _ms.Length; if (_count < _ms.Length) _count++;
        }
        public float AverageMs { get { if (_count == 0) return 0f; float s = 0f; for (int i = 0; i < _count; i++) s += _ms[i]; return s / _count; } }
        public float WorstMs { get { float w = 0f; for (int i = 0; i < _count; i++) if (_ms[i] > w) w = _ms[i]; return w; } }
        public float Percentile(float p01)
        {
            if (_count == 0) return 0f;
            var tmp = new float[_count]; Array.Copy(_ms, tmp, _count); Array.Sort(tmp);
            int idx = (int)Math.Round((Math.Max(0f, Math.Min(1f, p01))) * (_count - 1));
            return tmp[idx];
        }
        public void Clear() { _count = 0; _head = 0; }
    }

    /// <summary>
    /// Regras de predição do pré-carregamento (t547u/t548u). Princípio: NUNCA travar o jogo.
    /// - Só começa a cena com o herói dentro do raio (25–40 m), se aproximando, fora de combate e com frame estável.
    /// - Só 1 cena parqueada por vez (allowSceneActivation=false, prioridade Low) e só se couber no orçamento de memória.
    /// - Unity não aborta LoadSceneAsync parqueado: ao se afastar a cena fica "stale" (mantida, custo de 1 cena);
    ///   se outra transição for pedida, a parqueada é ativada escondida sob o loading com init suprimido e descartada.
    /// - Vídeos: no máximo <see cref="MaxPreparedVideos"/> VideoPlayers preparados e pausados no 1º frame.
    /// </summary>
    public static class ScenePreloadRules
    {
        public const float MinStartRadius = 25f;
        public const float MaxStartRadius = 40f;
        public const float DefaultStartRadius = 32f;
        /// <summary>Raio da fogueira do Rest (sonho): menor, a fogueira é um ponto de parada.</summary>
        public const float CampStartRadius = 14f;
        public const float StaleRadiusFactor = 1.6f;
        public const float VideoPrepareRadiusFactor = 1.75f;
        public const int MaxPreparedVideos = 2;
        public const float MinDwellSecondsBeforeSceneLoad = 0.6f;
        /// <summary>Orçamento de memória livre exigido para parquear uma cena (MB do sistema reportado pela Unity).</summary>
        public const long DefaultMemoryBudgetBytes = 1536L * 1024L * 1024L;
        public const float HitchMs = 50f;

        public static float ClampRadius(float r) => Math.Max(MinStartRadius, Math.Min(MaxStartRadius, r <= 0f ? DefaultStartRadius : r));

        /// <summary>Índice do melhor candidato (disponível, dentro do raio, mais próximo) ou -1.</summary>
        /// <param name="requireSceneLoad">true: ignora candidatos só-de-vídeo (para escolher a cena a estacionar).</param>
        public static int PickBest(IList<PreloadCandidate> candidates, float radiusFactor = 1f, bool requireSceneLoad = false)
        {
            int best = -1; float bestD = float.MaxValue;
            if (candidates == null) return -1;
            for (int i = 0; i < candidates.Count; i++)
            {
                var c = candidates[i];
                if (!c.Available || string.IsNullOrEmpty(c.SceneName)) continue;
                if (requireSceneLoad && !c.AllowSceneLoad) continue;
                if (c.Distance > c.StartRadius * radiusFactor) continue;
                if (c.Distance < bestD) { bestD = c.Distance; best = i; }
            }
            return best;
        }

        /// <summary>Frame liberado para trabalho de fundo: média ≤ alvo×1.15, nenhum hitch recente e fora de combate pesado.</summary>
        public static bool FrameBudgetAllows(float avgMs, float worstMs, float targetFrameMs, bool inHeavyCombat)
        {
            if (inHeavyCombat) return false;
            float target = targetFrameMs <= 0f ? 16.67f : targetFrameMs;
            if (avgMs > target * 1.15f) return false;
            if (worstMs > Math.Max(HitchMs, target * 3f)) return false;
            return true;
        }

        public static bool WithinMemoryBudget(long freeBytes, long budgetBytes) => freeBytes < 0 || freeBytes >= budgetBytes;

        public static bool ShouldStartSceneLoad(PreloadCandidate c, float dwellSeconds, bool alreadyParked, bool budgetOk, bool memoryOk, bool transitionRunning)
        {
            if (alreadyParked || transitionRunning || !budgetOk || !memoryOk) return false;
            if (!c.Available || !c.AllowSceneLoad || string.IsNullOrEmpty(c.SceneName)) return false;
            if (c.Distance > c.StartRadius) return false;
            if (!c.Approaching && dwellSeconds < MinDwellSecondsBeforeSceneLoad * 2f) return false;
            return dwellSeconds >= MinDwellSecondsBeforeSceneLoad;
        }

        /// <summary>Parqueada ficou para trás: herói além de raio×1.6 de toda transição que leva àquela cena.</summary>
        public static bool IsStale(string parkedScene, IList<PreloadCandidate> candidates)
        {
            if (string.IsNullOrEmpty(parkedScene)) return false;
            if (candidates == null) return true;
            for (int i = 0; i < candidates.Count; i++)
            {
                var c = candidates[i];
                if (!string.Equals(c.SceneName, parkedScene, StringComparison.Ordinal)) continue;
                if (c.Available && c.Distance <= c.StartRadius * StaleRadiusFactor) return false;
            }
            return true;
        }

        public static PreloadRequestResolution ResolveRequest(string parkedScene, string requestedScene)
        {
            if (string.IsNullOrEmpty(parkedScene)) return PreloadRequestResolution.LoadFresh;
            return string.Equals(parkedScene, requestedScene, StringComparison.Ordinal)
                ? PreloadRequestResolution.UseParked
                : PreloadRequestResolution.DiscardParkedThenLoad;
        }

        /// <summary>Até <see cref="MaxPreparedVideos"/> mapIds (mais próximos primeiro) cujos vídeos devem ficar preparados.</summary>
        public static List<string> MapIdsToPrepare(IList<PreloadCandidate> candidates)
        {
            var result = new List<string>(MaxPreparedVideos);
            if (candidates == null) return result;
            var order = new List<int>();
            for (int i = 0; i < candidates.Count; i++)
            {
                var c = candidates[i];
                if (!c.Available || string.IsNullOrEmpty(c.MapId)) continue;
                if (c.Distance > c.StartRadius * VideoPrepareRadiusFactor) continue;
                order.Add(i);
            }
            order.Sort((a, b) => candidates[a].Distance.CompareTo(candidates[b].Distance));
            foreach (int i in order)
            {
                string id = candidates[i].MapId;
                if (!result.Contains(id)) result.Add(id);
                if (result.Count >= MaxPreparedVideos) break;
            }
            return result;
        }
    }
}
