using System;
using System.Collections.Generic;
using PlanetDiscover.Core.Combat;
using PlanetDiscover.Core.Combat.FFXI;
using PlanetDiscover.Core.Items;
using PlanetDiscover.Core.Monsters;

namespace PlanetDiscover.Presentation
{
    /// <summary>
    /// Regras puras (sem Unity) do status que o golpe de um monstro do MAPA aplica no herói/parceiro.
    ///
    /// Antes: só o Lobo de Lava (Rajada de Magma) aplicava Queimadura; o InflictsStatus das habilidades de monstro
    /// (MonsterBattleCatalog) só valia na batalha tática. Agora todo golpe de monstro do mapa rola a chance de aplicar:
    ///   1) o primeiro/sorteado InflictsStatus de debuff do perfil de batalha da espécie (MonsterBattleCatalog), se existir;
    ///   2) senão, o status do elemento forte da espécie no bestiário (Fogo→Queimadura, Gelo→Lentidão, Sombra→Silêncio),
    ///      Veneno por nome da espécie, e General de Terra→Lentidão (peso da pedra).
    /// Chance base por patamar; a resistência do alvo (Fogo para Burn, Veneno para Poison, Resistances para o resto) reduz a chance;
    /// imunidade de poção e passiva de equipamento bloqueiam como no motor tático (TacticalCombatEngine.ApplyStatus).
    /// Controle pesado (Stun/Sleep/Stop/Petrify/…) sai com a metade da chance e no máximo <see cref="HeavyControlMaxSeconds"/> s.
    /// </summary>
    public static class WorldMonsterStatusRules
    {
        public const float SoldierBaseChance = 0.20f;
        public const float GeneralBaseChance = 0.30f;
        public const float MinSeconds = 3f;
        public const float MaxSeconds = 8f;
        public const float HeavyControlMaxSeconds = 2.5f;
        public const float HeavyControlChanceScale = 0.5f;

        public const float FireBurnSeconds = 6f;
        public const float IceSlowSeconds = 5f;
        public const float DarkSilenceSeconds = 4f;
        public const float PoisonSeconds = 6f;

        public struct Offer
        {
            public StatusEffectType Type;
            public float Seconds;
            public float BaseChance;
            public ElementType Element;
            public bool IsNone => Type == StatusEffectType.None;
        }

        public enum Outcome { NoOffer, NotRolled, Immune, GearBlocked, Applied, Refreshed }

        public static bool IsHeavyControl(StatusEffectType t)
        {
            switch (t)
            {
                case StatusEffectType.Stun:
                case StatusEffectType.Sleep:
                case StatusEffectType.Stop:
                case StatusEffectType.Petrify:
                case StatusEffectType.Doom:
                case StatusEffectType.Charm:
                case StatusEffectType.Confuse:
                case StatusEffectType.Immobilize:
                case StatusEffectType.Disable:
                case StatusEffectType.Toad:
                    return true;
                default: return false;
            }
        }

        public static float BaseChanceFor(MonsterCombatRank rank)
            => rank == MonsterCombatRank.General || rank == MonsterCombatRank.UniqueBoss ? GeneralBaseChance : SoldierBaseChance;

        /// <summary>Elemento do popup/aro do status (Burn=Fogo, Poison=Veneno…).</summary>
        public static ElementType ElementOf(StatusEffectType t)
        {
            switch (t)
            {
                case StatusEffectType.Burn: return ElementType.Fire;
                case StatusEffectType.Slow: return ElementType.Ice;
                case StatusEffectType.Silence: return ElementType.Dark;
                default: return ElementType.Physical;
            }
        }

        /// <summary>
        /// Define o que o golpe da espécie pode aplicar. pickRoll (0..1) escolhe entre várias habilidades do perfil.
        /// Retorna Offer.IsNone quando a espécie não aplica status nenhum.
        /// </summary>
        public static Offer Resolve(string speciesId, MonsterCombatRank rank, double pickRoll)
        {
            var offer = new Offer();
            if (string.IsNullOrEmpty(speciesId)) return offer;

            // 1) Perfil de batalha da espécie (InflictsStatus de debuff).
            var profile = MonsterBattleCatalog.Get(speciesId);
            if (profile != null && profile.Skills != null)
            {
                var cands = new List<MonsterSkillDefinition>(4);
                for (int i = 0; i < profile.Skills.Count; i++)
                {
                    var sk = profile.Skills[i];
                    if (sk != null && sk.InflictsStatus != StatusEffectType.None && PotionBuffSystem.IsDebuff(sk.InflictsStatus)) cands.Add(sk);
                }
                if (cands.Count > 0)
                {
                    int idx = Math.Min(cands.Count - 1, Math.Max(0, (int)(pickRoll * cands.Count)));
                    var sk = cands[idx];
                    return Build(sk.InflictsStatus, sk.StatusDuration, BaseChanceFor(rank), sk.Element);
                }
            }

            // 2) Fallback pelo bestiário / nome da espécie.
            string lower = speciesId.ToLowerInvariant();
            if (lower.Contains("venom") || lower.Contains("toxic") || lower.Contains("poison") || lower.Contains("spore"))
                return Build(StatusEffectType.Poison, PoisonSeconds, BaseChanceFor(rank), ElementType.Earth);

            var entry = MonsterBestiaryCodex.GetMonster(speciesId);
            if (entry == null) return offer;
            switch (entry.StrongElement)
            {
                case ElementType.Fire: return Build(StatusEffectType.Burn, FireBurnSeconds, BaseChanceFor(rank), ElementType.Fire);
                case ElementType.Ice: return Build(StatusEffectType.Slow, IceSlowSeconds, BaseChanceFor(rank), ElementType.Ice);
                case ElementType.Dark: return Build(StatusEffectType.Silence, DarkSilenceSeconds, BaseChanceFor(rank), ElementType.Dark);
                case ElementType.Earth:
                    if (rank == MonsterCombatRank.General || rank == MonsterCombatRank.UniqueBoss)
                        return Build(StatusEffectType.Slow, IceSlowSeconds, GeneralBaseChance, ElementType.Earth);
                    break;
            }
            return offer;
        }

        private static Offer Build(StatusEffectType t, float seconds, float chance, ElementType element)
        {
            bool heavy = IsHeavyControl(t);
            return new Offer
            {
                Type = t,
                Seconds = heavy ? Math.Min(HeavyControlMaxSeconds, Math.Max(1f, seconds)) : Math.Min(MaxSeconds, Math.Max(MinSeconds, seconds)),
                BaseChance = heavy ? chance * HeavyControlChanceScale : chance,
                Element = element
            };
        }

        /// <summary>Chance final depois da resistência do alvo ao status (0..1).</summary>
        public static float EffectiveChance(CombatUnitState target, Offer offer)
        {
            if (offer.IsNone) return 0f;
            float res = target != null ? target.GetEffectiveResistanceForStatus(offer.Type) : 0f;
            res = Math.Min(100f, Math.Max(0f, res));
            return Math.Max(0f, Math.Min(1f, offer.BaseChance * (1f - res / 100f)));
        }

        /// <summary>Rola chance, imunidade de poção e passiva de equipamento; aplica ou renova o status no alvo.</summary>
        public static Outcome TryInflict(CombatUnitState target, Offer offer, Random rng)
        {
            if (target == null || target.Statuses == null || offer.IsNone) return Outcome.NoOffer;
            if (target.IsDowned || target.CurrentHp <= 0) return Outcome.NoOffer;
            if (rng == null || rng.NextDouble() >= EffectiveChance(target, offer)) return Outcome.NotRolled;
            if (target.HasDebuffImmunity && PotionBuffSystem.IsDebuff(offer.Type)) return Outcome.Immune;
            if (GearPassiveEffectsEngine.IsStatusBlockedByGear(target, offer.Type, rng)) return Outcome.GearBlocked;
            bool had = MapStatusRules.Has(target.Statuses, offer.Type);
            MapStatusRules.ApplyOrRefresh(target.Statuses, offer.Type, offer.Seconds);
            return had ? Outcome.Refreshed : Outcome.Applied;
        }
    }
}
