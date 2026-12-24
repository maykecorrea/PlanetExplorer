using System;
using System.Collections.Generic;

namespace PlanetDiscover.Core.Combat.FFXI
{
    public sealed class EnmityEntry
    {
        public string UnitId;
        public float CumulativeEnmity; // CE: cap 30.000, não decai com tempo
        public float VolatileEnmity;   // VE: cap 30.000, decai -60/s
        public long LastActionOrder;   // Desempate no teto de 60.000 TE

        public float TotalEnmity => Math.Min(EnmityTable.CapTotalEnmity, CumulativeEnmity + VolatileEnmity);
    }

    /// <summary>
    /// Sistema duplo de Ameaça (Enmity) fiel ao FFXI:
    /// TE = CE (cap 30.000) + VE (cap 30.000, decai -60/s) -> cap global 60.000 com desempate por última ação.
    /// </summary>
    public sealed class EnmityTable
    {
        public const float CapCumulativeEnmity = 30000f;
        public const float CapVolatileEnmity = 30000f;
        public const float CapTotalEnmity = 60000f;
        public const float VolatileDecayPerSecond = 60f;
        public const float ShadowLossCePenalty = 25f;
        public const float EnfeeblingHitCePenalty = 80f;

        private readonly Dictionary<string, EnmityEntry> _entries = new Dictionary<string, EnmityEntry>();
        private long _actionSeq;

        public EnmityEntry GetOrCreate(string unitId)
        {
            if (!_entries.TryGetValue(unitId, out var e))
            {
                e = new EnmityEntry { UnitId = unitId };
                _entries[unitId] = e;
            }
            return e;
        }

        public IReadOnlyCollection<EnmityEntry> Entries => _entries.Values;

        public void AddEnmity(string unitId, float ceDelta, float veDelta, float enmityModifierPercent = 0f)
        {
            if (string.IsNullOrEmpty(unitId)) return;
            var e = GetOrCreate(unitId);
            float mult = 1f + Math.Max(-0.50f, Math.Min(2.00f, enmityModifierPercent / 100f));
            e.CumulativeEnmity = Clamp(e.CumulativeEnmity + ceDelta * mult, 0f, CapCumulativeEnmity);
            e.VolatileEnmity = Clamp(e.VolatileEnmity + veDelta * mult, 0f, CapVolatileEnmity);
            e.LastActionOrder = ++_actionSeq;
        }

        /// <summary>Provoke padrão FFXI: +1800 VE, 0 CE (dura exatos 30s a -60 VE/s).</summary>
        public void ApplyProvoke(string unitId, float enmityModifierPercent = 0f) =>
            AddEnmity(unitId, 0f, 1800f, enmityModifierPercent);

        /// <summary>Perda de CE ao sofrer dano: 1800 * Dano / HP Máximo.</summary>
        public void ApplyDamageTakenPenalty(string unitId, int damageTaken, int maxHp)
        {
            if (damageTaken <= 0 || maxHp <= 0 || !_entries.TryGetValue(unitId, out var e)) return;
            float ceLoss = 1800f * ((float)damageTaken / maxHp);
            e.CumulativeEnmity = Math.Max(0f, e.CumulativeEnmity - ceLoss);
        }

        public void ApplyShadowLossPenalty(string unitId)
        {
            if (_entries.TryGetValue(unitId, out var e))
                e.CumulativeEnmity = Math.Max(0f, e.CumulativeEnmity - ShadowLossCePenalty);
        }

        public void ApplyEnfeeblingPenalty(string unitId)
        {
            if (_entries.TryGetValue(unitId, out var e))
                e.CumulativeEnmity = Math.Max(0f, e.CumulativeEnmity - EnfeeblingHitCePenalty);
        }

        /// <summary>Super Jump / Enmity Douse: zera CE e VE.</summary>
        public void ResetEnmity(string unitId)
        {
            if (_entries.TryGetValue(unitId, out var e))
            {
                e.CumulativeEnmity = 0f;
                e.VolatileEnmity = 0f;
            }
        }

        /// <summary>High Jump: reduz CE e VE pela metade.</summary>
        public void HalveEnmity(string unitId)
        {
            if (_entries.TryGetValue(unitId, out var e))
            {
                e.CumulativeEnmity *= 0.5f;
                e.VolatileEnmity *= 0.5f;
            }
        }

        /// <summary>Collaborator (25%) / Accomplice (50%): transfere fração de CE e VE de um aliado para o ladrão.</summary>
        public void TransferEnmity(string fromUnitId, string toUnitId, float fraction)
        {
            if (!_entries.TryGetValue(fromUnitId, out var src)) return;
            float f = Clamp(fraction, 0f, 1f);
            float ceMove = src.CumulativeEnmity * f;
            float veMove = src.VolatileEnmity * f;
            src.CumulativeEnmity -= ceMove;
            src.VolatileEnmity -= veMove;
            AddEnmity(toUnitId, ceMove, veMove);
        }

        /// <summary>Troca integralmente CE, VE e ordem da última ação entre dois UnitIds (ex.: troca [TAB] herói ↔ parceiro).</summary>
        public void SwapUnitIds(string unitA, string unitB)
        {
            if (string.IsNullOrEmpty(unitA) || string.IsNullOrEmpty(unitB) || string.Equals(unitA, unitB, StringComparison.Ordinal))
                return;
            bool hasA = _entries.TryGetValue(unitA, out var entryA);
            bool hasB = _entries.TryGetValue(unitB, out var entryB);
            if (!hasA && !hasB) return;

            float ceA = hasA ? entryA.CumulativeEnmity : 0f;
            float veA = hasA ? entryA.VolatileEnmity : 0f;
            long ordA = hasA ? entryA.LastActionOrder : 0L;

            float ceB = hasB ? entryB.CumulativeEnmity : 0f;
            float veB = hasB ? entryB.VolatileEnmity : 0f;
            long ordB = hasB ? entryB.LastActionOrder : 0L;

            if (hasB)
            {
                var targetA = GetOrCreate(unitA);
                targetA.CumulativeEnmity = ceB;
                targetA.VolatileEnmity = veB;
                targetA.LastActionOrder = ordB;
            }
            else if (hasA)
            {
                _entries.Remove(unitA);
            }

            if (hasA)
            {
                var targetB = GetOrCreate(unitB);
                targetB.CumulativeEnmity = ceA;
                targetB.VolatileEnmity = veA;
                targetB.LastActionOrder = ordA;
            }
            else if (hasB)
            {
                _entries.Remove(unitB);
            }
        }

        /// <summary>Decai VE em -60/s para todos os combatentes.</summary>
        public void Tick(float dt)
        {
            if (dt <= 0f) return;
            float decay = VolatileDecayPerSecond * dt;
            foreach (var e in _entries.Values)
            {
                if (e.VolatileEnmity > 0f)
                    e.VolatileEnmity = Math.Max(0f, e.VolatileEnmity - decay);
            }
        }

        /// <summary>Retorna o UnitId com maior TE (em caso de empate no teto 60.000, vence quem executou a última ação).</summary>
        public string GetTopHateUnitId(Func<string, bool> isAlivePredicate = null)
        {
            EnmityEntry best = null;
            foreach (var e in _entries.Values)
            {
                if (e.TotalEnmity <= 0f) continue;
                if (isAlivePredicate != null && !isAlivePredicate(e.UnitId)) continue;
                if (best == null
                    || e.TotalEnmity > best.TotalEnmity + 0.001f
                    || (Math.Abs(e.TotalEnmity - best.TotalEnmity) <= 0.001f && e.LastActionOrder > best.LastActionOrder))
                {
                    best = e;
                }
            }
            return best?.UnitId;
        }

        private static float Clamp(float v, float min, float max) => v < min ? min : (v > max ? max : v);
    }
}
