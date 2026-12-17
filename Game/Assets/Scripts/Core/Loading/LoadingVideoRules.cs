using System;
using System.Collections.Generic;

namespace PlanetDiscover.Core.Loading
{
    /// <summary>
    /// Nomes previsíveis dos vídeos de loading em StreamingAssets/Videos/Loading/ (t545u/t546u: vídeo em TODAS as telas).
    /// Ordem de busca: loading_&lt;mapId&gt;.mp4 → &lt;nome da arte estática&gt;.mp4 (agrupa aliases do mesmo mapa)
    /// → loading_&lt;cena&gt;.mp4 → loading_default.mp4 → fallback procedural (nebulosa animada).
    /// Mapas do sonho usam o próprio id (dream_errante.mp4 …) sem cair no default.
    /// </summary>
    public static class LoadingVideoRules
    {
        public const string RelativeFolder = "Videos/Loading";
        public const string DefaultFile = "loading_default.mp4";
        public const float MinDisplaySeconds = 3.0f;
        public const float FadeInSeconds = 0.35f;
        public const float FadeOutSeconds = 0.45f;

        public static string Sanitize(string key)
        {
            if (string.IsNullOrEmpty(key)) return string.Empty;
            var chars = new System.Text.StringBuilder(key.Length);
            foreach (char ch in key.Trim().ToLowerInvariant())
            {
                if ((ch >= 'a' && ch <= 'z') || (ch >= '0' && ch <= '9') || ch == '_') chars.Append(ch);
                else if (ch == '-' || ch == ' ' || ch == '.') chars.Append('_');
            }
            return chars.ToString();
        }

        public static bool IsDreamMap(string mapId) =>
            !string.IsNullOrEmpty(mapId) && mapId.StartsWith("dream_", StringComparison.OrdinalIgnoreCase);

        /// <summary>Basename da arte estática atual (ex.: "Textures/UI/Loading/loading_khardun_cavern" → "loading_khardun_cavern").</summary>
        public static string ArtBaseName(string backgroundResourcePath)
        {
            if (string.IsNullOrEmpty(backgroundResourcePath)) return string.Empty;
            int slash = backgroundResourcePath.LastIndexOf('/');
            return Sanitize(slash >= 0 ? backgroundResourcePath.Substring(slash + 1) : backgroundResourcePath);
        }

        /// <summary>Arquivo "principal" esperado para uma tela (o que o Mayke deve entregar).</summary>
        public static string PrimaryFileFor(string mapId, string backgroundResourcePath)
        {
            if (IsDreamMap(mapId)) return Sanitize(mapId) + ".mp4";
            string art = ArtBaseName(backgroundResourcePath);
            if (!string.IsNullOrEmpty(art)) return art + ".mp4";
            return "loading_" + Sanitize(mapId) + ".mp4";
        }

        public static List<string> CandidateFiles(string mapId, string backgroundResourcePath, string sceneName)
        {
            var list = new List<string>(5);
            void Add(string f) { if (!string.IsNullOrEmpty(f) && f != ".mp4" && !list.Contains(f)) list.Add(f); }
            if (IsDreamMap(mapId))
            {
                Add(Sanitize(mapId) + ".mp4");
                return list; // sonho nunca cai no vídeo genérico: sem arquivo → nebulosa onírica procedural
            }
            string m = Sanitize(mapId);
            if (m.Length > 0) Add(m.StartsWith("loading_", StringComparison.Ordinal) ? m + ".mp4" : "loading_" + m + ".mp4");
            string art = ArtBaseName(backgroundResourcePath);
            if (art.Length > 0) Add(art + ".mp4");
            string s = Sanitize(sceneName);
            if (s.Length > 0) Add("loading_" + s + ".mp4");
            Add(DefaultFile);
            return list;
        }

        /// <summary>Primeiro candidato que existe (relativo a StreamingAssets), ou null → fallback procedural.</summary>
        public static string ResolveRelativePath(string mapId, string backgroundResourcePath, string sceneName, Func<string, bool> relativeExists)
        {
            if (relativeExists == null) return null;
            foreach (var f in CandidateFiles(mapId, backgroundResourcePath, sceneName))
            {
                string rel = RelativeFolder + "/" + f;
                bool ok;
                try { ok = relativeExists(rel); } catch { ok = false; }
                if (ok) return rel;
            }
            return null;
        }

        /// <summary>Hora de revelar a cena: carregada (≥ 0.9) E tempo mínimo cumprido. Nunca depende do vídeo (vídeo travado não segura o jogo).</summary>
        public static bool ReadyToActivate(float asyncProgress01, float elapsedUnscaled, float minSeconds)
        {
            if (float.IsNaN(asyncProgress01) || float.IsNaN(elapsedUnscaled) || float.IsNaN(minSeconds))
                return false;
            return asyncProgress01 >= 0.9f - 1e-4f && elapsedUnscaled >= minSeconds;
        }

        /// <summary>Barra visual: mistura progresso real e tempo mínimo (nunca volta para trás, nunca chega a 100% antes da hora).</summary>
        public static float VisualProgress(float asyncProgress01, float elapsedUnscaled, float minSeconds)
        {
            float safeAsync = (float.IsNaN(asyncProgress01) || float.IsNegativeInfinity(asyncProgress01)) ? 0f : asyncProgress01;
            float safeElapsed = (float.IsNaN(elapsedUnscaled) || float.IsNegativeInfinity(elapsedUnscaled)) ? 0f : elapsedUnscaled;
            float safeMin = float.IsNaN(minSeconds) ? 0f : minSeconds;
            float real = Math.Max(0f, Math.Min(1f, safeAsync / 0.9f));
            float time = safeMin <= 0f ? 1f : Math.Max(0f, Math.Min(1f, safeElapsed / safeMin));
            return Math.Max(0.02f, Math.Min(0.97f, Math.Min(real, time) * 0.97f));
        }
    }
}
