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
        public readonly SquadBattleSim Sim;
        public readonly SquadMapLayout Map;
        public readonly SquadAiDirector Ai;
        public readonly SquadSelection Selection;
        public readonly List<int> HeroIds;
        public readonly List<SquadEvent> FrameEvents = new List<SquadEvent>();
        public float TimeScale = 1f;
        public bool Paused;
        private float _accumulator;

        public SquadFaction Human => Sim.HumanFaction;

        public SquadBattleSession(IList<string> partyMemberIds, string protagonistName = null, SquadAiDifficulty difficulty = SquadAiDifficulty.Normal,
            int seed = 1337, Func<string, int, List<ClassSkillBarSlotData>> skillProvider = null)
        {
            Map = SquadMapCatalog.AuroraRiftLayout();
            Sim = new SquadBattleSim(Map.WidthTiles, Map.HeightTiles, seed);
            var heroes = new List<SquadHeroDef>();
            var ids = partyMemberIds != null && partyMemberIds.Count > 0 ? partyMemberIds : (IList<string>)SquadHeroFactory.DefaultPartyIds;
            foreach (var id in ids)
            {
                if (heroes.Count >= 3) break;
                var h = SquadHeroFactory.BuildFromParty(id, SquadFaction.Expedition, protagonistName, skillProvider);
                if (h != null) heroes.Add(h);
            }
            var voidHero = SquadHeroFactory.BuildVoidChampion(skillProvider);
            HeroIds = SquadMapCatalog.BuildAuroraRift(Sim, Map, heroes, voidHero);
            Ai = new SquadAiDirector(Sim, SquadFaction.Void, difficulty);
            Selection = new SquadSelection(SquadFaction.Expedition);
            FlushEvents();
        }

        /// <summary>Avança em passos fixos; acumula os eventos do frame em <see cref="FrameEvents"/>.</summary>
        public void Advance(float realDeltaSeconds)
        {
            FrameEvents.Clear();
            if (Paused) return;
            _accumulator += Math.Min(0.25f, Math.Max(0f, realDeltaSeconds)) * TimeScale;
            int guard = 0;
            while (_accumulator >= SquadBattleSim.FixedStep && guard++ < 12)
            {
                _accumulator -= SquadBattleSim.FixedStep;
                Sim.Tick(SquadBattleSim.FixedStep);
                Ai.Tick(SquadBattleSim.FixedStep);
                FlushEvents();
            }
            Selection.Prune(Sim);
        }

        private void FlushEvents()
        {
            FrameEvents.AddRange(Sim.Events);
            Sim.Events.Clear();
            Ai.OnEventsCleared();
        }
    }
}
