using System;
using System.Collections.Generic;
using PlanetDiscover.Core.World;

namespace PlanetDiscover.Core.TimeEvents
{
    public enum SpecialEventType
    {
        None = 0,
        MeteorShower = 1,
        PirateRaid = 2,
        NomadMerchant = 3,
        SolarEclipse = 4,
        BioBloom = 5
    }

    [Serializable]
    public class ActiveSpecialEvent
    {
        public SpecialEventType EventType;
        public string Title;
        public string Description;
        public int RemainingDays;
        public bool Resolved;
    }

    public class SpecialEventOutcome
    {
        public ActiveSpecialEvent TriggeredEvent;
        public int MeteorsSpawned;
        public int CropsDamaged;
        public bool ShieldBlockedDamage;
        public string LogMessage;
    }

    /// <summary>
    /// Gerencia eventos especiais diários e cósmicos integrando Fazenda, Combate e Base.
    /// </summary>
    public class SpecialEventsEngine
    {
        public ActiveSpecialEvent CurrentEvent { get; private set; }
        public float CombatElementalMultiplier => CurrentEvent?.EventType == SpecialEventType.SolarEclipse ? 1.30f : 1.0f;
        public float CropGrowthMultiplier => CurrentEvent?.EventType == SpecialEventType.BioBloom ? 1.75f : 1.0f;
        public bool IsNomadMerchantActive => CurrentEvent?.EventType == SpecialEventType.NomadMerchant && !CurrentEvent.Resolved;
        public bool IsPirateRaidPending => CurrentEvent?.EventType == SpecialEventType.PirateRaid && !CurrentEvent.Resolved;

        public SpecialEventOutcome EvaluateNewDay(
            WorldGrid3D grid,
            GalacticClock clock,
            int planetaryShieldLevel,
            int planetDangerLevel,
            Random rng)
        {
            var outcome = new SpecialEventOutcome();

            if (CurrentEvent != null)
            {
                CurrentEvent.RemainingDays--;
                if (CurrentEvent.RemainingDays <= 0 || CurrentEvent.Resolved)
                    CurrentEvent = null;
            }

            if (CurrentEvent != null)
                return outcome;

            // Probabilidade diária de evento especial (aprox. 35%)
            double roll = rng.NextDouble();
            if (roll > 0.35 + planetDangerLevel * 0.04)
                return outcome;

            double pick = rng.NextDouble();
            SpecialEventType chosen;
            if (pick < 0.22) chosen = SpecialEventType.MeteorShower;
            else if (pick < 0.44) chosen = SpecialEventType.BioBloom;
            else if (pick < 0.66) chosen = SpecialEventType.NomadMerchant;
            else if (pick < 0.84) chosen = SpecialEventType.SolarEclipse;
            else chosen = SpecialEventType.PirateRaid;

            CurrentEvent = CreateEvent(chosen);
            outcome.TriggeredEvent = CurrentEvent;

            if (chosen == SpecialEventType.MeteorShower)
            {
                ApplyMeteorShower(grid, planetaryShieldLevel, rng, outcome);
            }
            else
            {
                outcome.LogMessage = $"Evento Especial: {CurrentEvent.Title} — {CurrentEvent.Description}";
            }

            return outcome;
        }

        public void ForceTriggerEvent(SpecialEventType type, WorldGrid3D grid, int planetaryShieldLevel, Random rng, SpecialEventOutcome outResult = null)
        {
            CurrentEvent = CreateEvent(type);
            if (outResult != null) outResult.TriggeredEvent = CurrentEvent;
            if (type == SpecialEventType.MeteorShower && grid != null)
            {
                ApplyMeteorShower(grid, planetaryShieldLevel, rng, outResult ?? new SpecialEventOutcome());
            }
        }

        public void MarkCurrentEventResolved()
        {
            if (CurrentEvent != null) CurrentEvent.Resolved = true;
        }

        public void RestoreEvent(ActiveSpecialEvent saved)
        {
            CurrentEvent = saved;
        }

        private static ActiveSpecialEvent CreateEvent(SpecialEventType type)
        {
            switch (type)
            {
                case SpecialEventType.MeteorShower:
                    return new ActiveSpecialEvent
                    {
                        EventType = type,
                        Title = "Chuva de Meteoros",
                        Description = "Fragmentos espaciais caíram no mapa gerando minério raro!",
                        RemainingDays = 1
                    };
                case SpecialEventType.PirateRaid:
                    return new ActiveSpecialEvent
                    {
                        EventType = type,
                        Title = "Invasão Pirata",
                        Description = "Saqueadores espaciais ameaçam a fazenda! Derrote-os em combate tático.",
                        RemainingDays = 1
                    };
                case SpecialEventType.NomadMerchant:
                    return new ActiveSpecialEvent
                    {
                        EventType = type,
                        Title = "Mercador Nômade Cósmico",
                        Description = "Uma nave mercante rara oferece itens com 25% de desconto hoje.",
                        RemainingDays = 1
                    };
                case SpecialEventType.SolarEclipse:
                    return new ActiveSpecialEvent
                    {
                        EventType = type,
                        Title = "Eclipse Cósmico",
                        Description = "Magias e habilidades elementais causam +30% de dano hoje.",
                        RemainingDays = 1
                    };
                default:
                    return new ActiveSpecialEvent
                    {
                        EventType = SpecialEventType.BioBloom,
                        Title = "Florescimento Bio-Solar",
                        Description = "Plantações crescem 75% mais rápido e animais ficam mais felizes!",
                        RemainingDays = 1
                    };
            }
        }

        private static void ApplyMeteorShower(WorldGrid3D grid, int shieldLevel, Random rng, SpecialEventOutcome outcome)
        {
            for (int i = 0; i < 3; i++)
            {
                int rx = rng.Next(-10, 11);
                int rz = rng.Next(-10, 11);
                var cell = grid.GetTile(rx, rz);
                if (cell.IsWalkable() && cell.Structure == null && cell.Crop == null)
                {
                    cell.ResourceNode = ResourceNodeType.FallenMeteor;
                    cell.ResourceUses = 2;
                    grid.MarkDirty(rx, rz, true);
                    outcome.MeteorsSpawned++;
                }
            }

            if (shieldLevel >= 1)
            {
                outcome.ShieldBlockedDamage = true;
                outcome.LogMessage = $"Chuva de Meteoros! Escudo Planetário protegeu a fazenda e {outcome.MeteorsSpawned} meteoros caíram no mapa.";
                return;
            }

            // Sem escudo planetário, pode danificar até 2 plantações desprotegidas
            var plots = new List<(int tx, int tz, TerrainCell3D cell)>(grid.EnumerateLoadedFarmPlots());
            for (int i = 0; i < plots.Count && outcome.CropsDamaged < 2; i++)
            {
                var p = plots[rng.Next(plots.Count)];
                if (p.cell.Crop != null && p.cell.Crop.HasSeed && !p.cell.Crop.IsWithered && rng.NextDouble() < 0.35)
                {
                    p.cell.Crop.IsWithered = true;
                    grid.MarkDirty(p.tx, p.tz, true);
                    outcome.CropsDamaged++;
                }
            }

            outcome.LogMessage = $"Chuva de Meteoros! {outcome.MeteorsSpawned} meteoros gerados e {outcome.CropsDamaged} plantações atingidas (construa Escudo Planetário!).";
        }
    }
}
