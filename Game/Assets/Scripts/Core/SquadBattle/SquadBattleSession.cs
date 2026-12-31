using System;
using System.Collections.Generic;
using PlanetDiscover.Core.Combat;

namespace PlanetDiscover.Core.SquadBattle
{
    /// <summary>
    /// Sessão completa de uma partida: simulação em passo fixo + IA + seleção do jogador + feed de eventos drenado.
    /// O Presentation só chama <see cref="Advance"/> por frame e lê <see cref="FrameEvents"/>.
    /// </summary>
    public sealed class SquadBattleSession
    {
        public const float MinTimeScale = 0.25f;
        public const float MaxTimeScale = 3.0f;
        public const int BaseMaxStepsPerAdvance = 12;

        public readonly SquadBattleSim Sim;
        public readonly SquadMapLayout Map;
        public readonly SquadAiDirector Ai;
        public readonly SquadSelection Selection;
        public readonly List<int> HeroIds;
        public readonly List<SquadEvent> FrameEvents = new List<SquadEvent>();
        private float _timeScale = 1f;
        private float _accumulator;

        /// <summary>Velocidade da simulação em [0.25, 3.0]; valores não finitos ou &lt;= 0 são normalizados para 1.0.</summary>
        public float TimeScale
        {
            get => _timeScale;
            set => _timeScale = NormalizeTimeScale(value);
        }

        /// <summary>Estado de pausa unificado com <see cref="SquadBattleSim.Paused"/>.</summary>
        public bool Paused
        {
            get => Sim != null && Sim.Paused;
            set
            {
                if (Sim != null) Sim.Paused = value;
            }
        }

        internal float Accumulator
        {
            get => _accumulator;
            set => _accumulator = (float.IsNaN(value) || float.IsInfinity(value) || value < 0f) ? 0f : value;
        }

        public SquadFaction Human => Sim.HumanFaction;
        public SquadFaction Enemy => ResolveEnemyFaction(Sim.HumanFaction);

        public static float NormalizeTimeScale(float value)
        {
            if (float.IsNaN(value) || float.IsInfinity(value) || value <= 0f) return 1.0f;
            if (value < MinTimeScale) return MinTimeScale;
            if (value > MaxTimeScale) return MaxTimeScale;
            return value;
        }

        private static SquadFaction ResolveEnemyFaction(SquadFaction human)
            => human == SquadFaction.Void ? SquadFaction.Expedition : SquadFaction.Void;

        public SquadBattleSession(
            IList<string> partyMemberIds,
            string protagonistName = null,
            SquadAiDifficulty difficulty = SquadAiDifficulty.Normal,
            int seed = 1337,
            Func<string, int, List<ClassSkillBarSlotData>> skillProvider = null,
            bool preserveStartupEvents = false)
        {
            Map = SquadMapCatalog.AuroraRiftLayout();
            Sim = new SquadBattleSim(Map.WidthTiles, Map.HeightTiles, seed);
            var heroes = BuildPartyHeroes(partyMemberIds, protagonistName, skillProvider, Sim.HumanFaction);
            var voidHero = SquadHeroFactory.BuildVoidChampion(skillProvider);
            HeroIds = SquadMapCatalog.BuildAuroraRift(Sim, Map, heroes, voidHero);
            Ai = new SquadAiDirector(Sim, ResolveEnemyFaction(Sim.HumanFaction), difficulty);
            Selection = new SquadSelection(Sim.HumanFaction);
            if (!preserveStartupEvents) FlushEvents();
        }

        private SquadBattleSession(
            SquadMapLayout map,
            SquadBattleSim sim,
            List<int> heroIds,
            SquadAiDifficulty difficulty,
            bool preserveStartupEvents = false)
        {
            Map = map;
            Sim = sim;
            HeroIds = heroIds ?? new List<int>();
            Ai = new SquadAiDirector(Sim, ResolveEnemyFaction(Sim.HumanFaction), difficulty);
            Selection = new SquadSelection(Sim.HumanFaction);
            if (!preserveStartupEvents) FlushEvents();
        }

        /// <summary>Cria uma sessão completa de Conquista Planetária (StarCraft + LoL + Warcraft) para um planeta.</summary>
        public static SquadBattleSession CreatePlanetaryConquest(
            string planetId,
            string planetName,
            int planetTier,
            IList<string> partyMemberIds,
            string protagonistName = null,
            SquadAiDifficulty difficulty = SquadAiDifficulty.Normal,
            int seed = 1337,
            Func<string, int, List<ClassSkillBarSlotData>> skillProvider = null,
            bool startWithoutPlayerMain = false,
            bool upkeepEnabled = true,
            bool preserveStartupEvents = false)
        {
            var map = SquadMapCatalog.PlanetaryConquestLayout(planetId, planetName, planetTier);
            var sim = new SquadBattleSim(map.WidthTiles, map.HeightTiles, seed);
            sim.UpkeepEnabled = upkeepEnabled;
            var heroes = BuildPartyHeroes(partyMemberIds, protagonistName, skillProvider, sim.HumanFaction);
            var generals = SquadConquestCatalog.GetDefendingGeneralsForPlanet(planetId, planetTier);
            var heroIds = SquadMapCatalog.BuildPlanetaryConquest(sim, map, planetId, planetName, planetTier, heroes, generals, startWithoutPlayerMain: startWithoutPlayerMain);
            sim.UpkeepEnabled = upkeepEnabled;
            return new SquadBattleSession(map, sim, heroIds, difficulty, preserveStartupEvents);
        }

        /// <summary>Cria uma sessão completa de Conquista Planetária a partir de uma <see cref="SquadPlanetTheaterSpec"/>.</summary>
        public static SquadBattleSession CreatePlanetaryConquest(
            SquadPlanetTheaterSpec theater,
            IList<string> partyMemberIds,
            string protagonistName = null,
            SquadAiDifficulty difficulty = SquadAiDifficulty.Normal,
            int seed = 1337,
            Func<string, int, List<ClassSkillBarSlotData>> skillProvider = null,
            bool startWithoutPlayerMain = false,
            SquadHeroDef voidHero = null,
            string leaderModelPathOverride = null,
            bool upkeepEnabled = true,
            bool preserveStartupEvents = false)
        {
            var resolvedTheater = theater ?? SquadPlanetTheaterCatalog.GetForPlanet(null);
            var sim = new SquadBattleSim(
                Math.Max(84, resolvedTheater.WidthTiles),
                Math.Max(84, resolvedTheater.HeightTiles),
                seed);
            sim.UpkeepEnabled = upkeepEnabled;
            var heroes = BuildPartyHeroes(partyMemberIds, protagonistName, skillProvider, sim.HumanFaction, leaderModelPathOverride);
            var heroIds = SquadMapCatalog.BuildForPlanet(sim, resolvedTheater, heroes, voidHero, startWithoutPlayerMain);
            var map = sim.ActiveMap ?? SquadMapCatalog.LayoutForTheater(resolvedTheater);
            sim.UpkeepEnabled = upkeepEnabled;
            return new SquadBattleSession(map, sim, heroIds, difficulty, preserveStartupEvents);
        }

        /// <summary>Captura um snapshot determinístico da sessão atual para salvar ou retomar a partida.</summary>
        public SquadBattleSnapshot ExportSnapshot() => SquadBattleSnapshot.Capture(this);

        /// <summary>Restaura um snapshot determinístico nesta sessão.</summary>
        public bool ImportSnapshot(SquadBattleSnapshot snapshot) => SquadBattleSnapshot.Restore(this, snapshot);

        private static List<SquadHeroDef> BuildPartyHeroes(
            IList<string> partyMemberIds,
            string protagonistName,
            Func<string, int, List<ClassSkillBarSlotData>> skillProvider,
            SquadFaction faction = SquadFaction.Expedition,
            string leaderModelPathOverride = null)
        {
            var heroes = new List<SquadHeroDef>();
            var ids = partyMemberIds != null && partyMemberIds.Count > 0 ? partyMemberIds : (IList<string>)SquadHeroFactory.DefaultPartyIds;
            foreach (var id in ids)
            {
                if (heroes.Count >= 5) break;
                var h = SquadHeroFactory.BuildFromParty(id, faction, protagonistName, skillProvider, leaderModelPathOverride);
                if (h != null) heroes.Add(h);
            }
            if (heroes.Count == 0 && SquadHeroFactory.DefaultPartyIds.Length > 0)
            {
                var fallback = SquadHeroFactory.BuildFromParty(
                    SquadHeroFactory.DefaultPartyIds[0],
                    faction,
                    protagonistName,
                    skillProvider,
                    leaderModelPathOverride);
                if (fallback != null) heroes.Add(fallback);
            }
            return heroes;
        }

        /// <summary>Avança em passos fixos; acumula os eventos do frame em <see cref="FrameEvents"/>.</summary>
        public void Advance(float realDeltaSeconds)
        {
            FrameEvents.Clear();
            if (Paused)
            {
                FlushEventsWhenPaused();
                return;
            }
            float scale = NormalizeTimeScale(_timeScale);
            _timeScale = scale;
            float clampedDt = (float.IsNaN(realDeltaSeconds) || float.IsInfinity(realDeltaSeconds) || realDeltaSeconds <= 0f)
                ? 0f
                : Math.Min(0.25f, realDeltaSeconds);
            int maxSteps = Math.Max(BaseMaxStepsPerAdvance, (int)Math.Ceiling(BaseMaxStepsPerAdvance * scale));
            float maxAccumulator = SquadBattleSim.FixedStep * maxSteps;
            _accumulator += clampedDt * scale;
            if (_accumulator > maxAccumulator) _accumulator = maxAccumulator;
            int guard = 0;
            while (_accumulator >= SquadBattleSim.FixedStep && guard++ < maxSteps)
            {
                if (Paused)
                {
                    FlushEventsWhenPaused();
                    break;
                }
                _accumulator -= SquadBattleSim.FixedStep;
                Sim.Tick(SquadBattleSim.FixedStep);
                if (!Paused) Ai.Tick(SquadBattleSim.FixedStep);
                FlushEvents();
                if (Sim.IsOver)
                {
                    _accumulator = 0f;
                    break;
                }
            }
            if (Sim.IsOver && Sim.Events.Count > 0) FlushEvents();
            else if (HasCriticalMatchEndEvent()) FlushCriticalEvents();
            Selection.Prune(Sim);
        }

        private static bool IsCriticalMatchEndEvent(SquadEventType type)
            => type == SquadEventType.Victory || type == SquadEventType.Defeat || type == SquadEventType.Draw;

        private void FlushEventsWhenPaused()
        {
            if (Sim == null || Sim.Events.Count == 0) return;
            if (Sim.IsOver)
            {
                FlushEvents();
                return;
            }
            FlushCriticalEvents();
        }

        private bool HasCriticalMatchEndEvent()
        {
            for (int i = 0; i < Sim.Events.Count; i++)
            {
                if (IsCriticalMatchEndEvent(Sim.Events[i].Type)) return true;
            }
            return false;
        }

        private void FlushCriticalEvents()
        {
            for (int i = 0; i < Sim.Events.Count; )
            {
                var ev = Sim.Events[i];
                if (IsCriticalMatchEndEvent(ev.Type))
                {
                    FrameEvents.Add(ev);
                    Sim.Events.RemoveAt(i);
                }
                else
                {
                    i++;
                }
            }
        }

        private void FlushEvents()
        {
            FrameEvents.AddRange(Sim.Events);
            Sim.Events.Clear();
            Ai.OnEventsCleared();
        }
    }
}
