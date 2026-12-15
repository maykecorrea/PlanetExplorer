using System;
using System.Collections.Generic;

namespace PlanetDiscover.Core.Combat
{
    /// <summary>Candidato a alvo para o "Próximo alvo" (Caps Lock): id estável + posição no chão.</summary>
    public struct TargetCandidate
    {
        public string Id;
        public float X, Z;
        public bool Targetable;
        public TargetCandidate(string id, float x, float z, bool targetable = true) { Id = id; X = x; Z = z; Targetable = targetable; }
    }

    /// <summary>Faixa visual do anel de alvo (cor/brilho): comum, elite (General) ou chefe.</summary>
    public enum TargetHighlightTier { Normal = 0, Elite = 1, Boss = 2 }

    /// <summary>
    /// Seleção pura do "Próximo alvo": 1º toque pega o inimigo vivo mais perto do herói que não é o alvo atual;
    /// toques seguidos andam para fora na lista ordenada por distância (e voltam ao começo no fim).
    /// A lista é refeita se ficou velha (&gt;1,5 s) ou se o herói andou muito (&gt;4 m).
    /// </summary>
    public sealed class NearestTargetCycler
    {
        public const float StaleSeconds = 1.5f;
        public const float RebuildMoveMeters = 4.0f;
        public const float DefaultMaxRangeMeters = 16f;

        private readonly List<string> _order = new List<string>();
        private float _builtAt = float.NegativeInfinity;
        private float _bx, _bz;
        private int _index = -1;

        public IReadOnlyList<string> Order => _order;
        public int Index => _index;

        public void Reset() { _order.Clear(); _index = -1; _builtAt = float.NegativeInfinity; }

        public bool NeedsRebuild(float heroX, float heroZ, float now)
        {
            if (_order.Count == 0) return true;
            if (now - _builtAt > StaleSeconds) return true;
            float dx = heroX - _bx, dz = heroZ - _bz;
            return dx * dx + dz * dz > RebuildMoveMeters * RebuildMoveMeters;
        }

        /// <summary>Id do próximo alvo, ou null se não houver nenhum válido além do atual.</summary>
        public string Next(IList<TargetCandidate> candidates, float heroX, float heroZ, float maxRangeMeters, string currentId, float now)
        {
            if (candidates == null || candidates.Count == 0) { Reset(); return null; }
            if (NeedsRebuild(heroX, heroZ, now)) Rebuild(candidates, heroX, heroZ, maxRangeMeters, now);
            if (_order.Count == 0) return null;
            for (int step = 1; step <= _order.Count; step++)
            {
                int i = (_index + step) % _order.Count;
                string id = _order[i];
                if (id == currentId) continue;
                if (!StillValid(candidates, id, heroX, heroZ, maxRangeMeters)) continue;
                _index = i;
                return id;
            }
            return null;
        }

        private void Rebuild(IList<TargetCandidate> candidates, float heroX, float heroZ, float maxRange, float now)
        {
            _order.Clear();
            var tmp = new List<KeyValuePair<float, string>>(candidates.Count);
            float r2 = maxRange * maxRange;
            for (int i = 0; i < candidates.Count; i++)
            {
                var c = candidates[i];
                if (!c.Targetable || string.IsNullOrEmpty(c.Id)) continue;
                float dx = c.X - heroX, dz = c.Z - heroZ, d2 = dx * dx + dz * dz;
                if (d2 > r2) continue;
                tmp.Add(new KeyValuePair<float, string>(d2, c.Id));
            }
            tmp.Sort((a, b) => a.Key != b.Key ? a.Key.CompareTo(b.Key) : string.CompareOrdinal(a.Value, b.Value));
            for (int i = 0; i < tmp.Count; i++) _order.Add(tmp[i].Value);
            _builtAt = now; _bx = heroX; _bz = heroZ; _index = -1;
        }

        private static bool StillValid(IList<TargetCandidate> candidates, string id, float hx, float hz, float maxRange)
        {
            for (int i = 0; i < candidates.Count; i++)
            {
                var c = candidates[i];
                if (c.Id != id) continue;
                if (!c.Targetable) return false;
                float dx = c.X - hx, dz = c.Z - hz;
                return dx * dx + dz * dz <= maxRange * maxRange * 1.21f; // pequena folga: andou um pouco
            }
            return false;
        }
    }

    /// <summary>Anel de alvo encantado: fino, brilho suave, raio pelo corpo do inimigo, cor por faixa.</summary>
    public static class TargetHighlightRules
    {
        public const float MinRadius = 0.55f, MaxRadius = 4.2f;
        public const float BossRadius = 3.4f;
        public const float PulseHz = 0.9f;
        public const float PulseRadiusAmplitude = 0.03f;

        public static float RingRadius(float bodyRadius, TargetHighlightTier tier)
        {
            if (tier == TargetHighlightTier.Boss) return BossRadius;
            float r = Math.Max(0f, bodyRadius) * 1.35f + 0.35f;
            if (tier == TargetHighlightTier.Elite) r += 0.15f;
            return r < MinRadius ? MinRadius : (r > MaxRadius ? MaxRadius : r);
        }

        /// <summary>Respiração do anel (0..1) — suave, sem piscar.</summary>
        public static float Pulse01(float timeSeconds)
        {
            return 0.5f + 0.5f * (float)Math.Sin(timeSeconds * PulseHz * 2.0 * Math.PI);
        }
    }
}
