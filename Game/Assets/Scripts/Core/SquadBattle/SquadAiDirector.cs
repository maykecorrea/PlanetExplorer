using System;
using System.Collections.Generic;
using PlanetDiscover.Core.Base;

namespace PlanetDiscover.Core.SquadBattle
{
    public enum SquadAiDifficulty { Easy = 0, Normal = 1, Hard = 2 }

    /// <summary>Snapshot serializável do estado interno de <see cref="SquadAiDirector"/>.</summary>
    [Serializable]
    public struct SquadAiDirectorState
    {
        public int WavesLaunched;
        public int TargetWorkers;
        public float ThinkInterval;
        public float FirstWaveSeconds;
        public float Timer;
        public int AttackThreshold;
        public bool Attacking;
        public Vec2 DefendPoint;
        public float DefendUntil;
        public int DefendPriority;
        public int CreepCampTarget;
        public int RelayTargetId;
        public int EventCursor;
        public int TacticalEventCursor;
        public float LastUnseenAmbushTime;
        public float NextOrbitalAllowedTime;
        public float NextWaveConfigTime;
    }

    /// <summary>
    /// Oponente IA (Legião do Vazio): macro estilo StarCraft (coletar, suprimento, quartéis, pesquisa) e micro estilo WC3
    /// (campeão caça acampamentos para subir de nível, ondas de ataque crescentes, defesa da base, retirada do campeão ferido).
    /// Usa exatamente a mesma API de comandos do jogador.
    /// </summary>
    public sealed class SquadAiDirector
    {
        private const float HeroRetreatHpThreshold = 0.30f;
        private const float CreepHeroMinHp01 = 0.50f;
        private const float StalledCancelSeconds = 25f;
        private const float StalledCancelBrokeSeconds = 18f;

        private struct RecentWorldImpact
        {
            public Vec2 Point;
            public float Radius;
            public float Time;
        }

        private struct HeroAbilityCandidate
        {
            public int Slot;
            public int Priority;
        }

        public readonly SquadFaction Faction;
        public readonly SquadAiDifficulty Difficulty;
        public readonly List<string> DecisionLog = new List<string>();
        public int WavesLaunched { get; private set; }
        public int TargetWorkers = 16;
        public float ThinkInterval = 0.90f;
        /// <summary>Respiro inicial antes da 1ª onda (Fácil 7 min, Normal 5 min 30 s, Difícil 4 min).</summary>
        public float FirstWaveSeconds = 330f;

        private readonly SquadBattleSim _sim;
        private float _timer;
        private int _attackThreshold;
        private bool _attacking;
        private Vec2 _defendPoint;
        private float _defendUntil = -1f;
        private int _defendPriority;
        private int _creepCampTarget;
        private int _relayTargetId;
        private int _eventCursor;
        private int _tacticalEventCursor;
        private long _lastEventSeq;
        private long _lastTacticalEventSeq;
        private float _lastUnseenAmbushTime = -999f;
        private float _nextOrbitalAllowedTime;
        private float _nextWaveConfigTime;

        private readonly Dictionary<int, float> _recentHitAttackers = new Dictionary<int, float>();
        private readonly List<int> _staleAttackersScratch = new List<int>();
        private readonly List<RecentWorldImpact> _recentOrbitalImpacts = new List<RecentWorldImpact>();
        private readonly List<RecentWorldImpact> _recentHazardImpacts = new List<RecentWorldImpact>();
        private readonly Dictionary<int, float> _stalledBuildingSince = new Dictionary<int, float>();
        private readonly Dictionary<int, float> _lastBuildProgress = new Dictionary<int, float>();
        private readonly List<int> _staleBuildingsScratch = new List<int>();
        private readonly HashSet<int> _relayKeepIds = new HashSet<int>();

        public SquadAiDirector(SquadBattleSim sim, SquadFaction faction, SquadAiDifficulty difficulty = SquadAiDifficulty.Normal)
        {
            _sim = sim;
            Faction = faction;
            Difficulty = difficulty;
            _attackThreshold = difficulty == SquadAiDifficulty.Easy ? 18 : difficulty == SquadAiDifficulty.Hard ? 12 : 14;
            sim.Player(faction).IncomeMultiplier = difficulty == SquadAiDifficulty.Easy ? 0.8f : difficulty == SquadAiDifficulty.Hard ? 1.25f : 1f;
            ThinkInterval = difficulty == SquadAiDifficulty.Easy ? 1.35f : difficulty == SquadAiDifficulty.Hard ? 0.55f : 0.90f;
            TargetWorkers = difficulty == SquadAiDifficulty.Easy ? 12 : difficulty == SquadAiDifficulty.Hard ? 22 : 16;
            FirstWaveSeconds = difficulty == SquadAiDifficulty.Easy ? 420f : difficulty == SquadAiDifficulty.Hard ? 240f : 330f;
            _nextOrbitalAllowedTime = difficulty == SquadAiDifficulty.Easy ? 105f : difficulty == SquadAiDifficulty.Hard ? 60f : 75f;
        }

        private SquadPlayerState Me => _sim.Player(Faction);
        private bool IsTutorialHoldActive() => Faction == SquadFaction.Void && _sim.TerraNovaTutorial != null && _sim.TerraNovaTutorial.ShouldHoldEnemyWaves;

        private static bool IsFinite(float v) => !float.IsNaN(v) && !float.IsInfinity(v);
        private static bool IsFinite(Vec2 v) => IsFinite(v.X) && IsFinite(v.Z);
        private static float SanitizeFinite(float v, float fallback, float min = float.MinValue, float max = float.MaxValue)
        {
            if (!IsFinite(v)) return fallback;
            return Math.Max(min, Math.Min(max, v));
        }

        public SquadAiDirectorState ExportAiState()
        {
            return new SquadAiDirectorState
            {
                WavesLaunched = WavesLaunched,
                TargetWorkers = TargetWorkers,
                ThinkInterval = ThinkInterval,
                FirstWaveSeconds = FirstWaveSeconds,
                Timer = _timer,
                AttackThreshold = _attackThreshold,
                Attacking = _attacking,
                DefendPoint = _defendPoint,
                DefendUntil = _defendUntil,
                DefendPriority = _defendPriority,
                CreepCampTarget = _creepCampTarget,
                RelayTargetId = _relayTargetId,
                EventCursor = _eventCursor,
                TacticalEventCursor = _tacticalEventCursor,
                LastUnseenAmbushTime = _lastUnseenAmbushTime,
                NextOrbitalAllowedTime = _nextOrbitalAllowedTime,
                NextWaveConfigTime = _nextWaveConfigTime
            };
        }

        public void ImportAiState(SquadAiDirectorState state)
        {
            float defaultThink = Difficulty == SquadAiDifficulty.Easy ? 1.35f : Difficulty == SquadAiDifficulty.Hard ? 0.55f : 0.90f;
            float defaultFirstWave = Difficulty == SquadAiDifficulty.Easy ? 420f : Difficulty == SquadAiDifficulty.Hard ? 240f : 330f;
            float defaultOrbital = Difficulty == SquadAiDifficulty.Easy ? 105f : Difficulty == SquadAiDifficulty.Hard ? 60f : 75f;
            WavesLaunched = Math.Max(0, state.WavesLaunched);
            TargetWorkers = Math.Max(1, state.TargetWorkers);
            ThinkInterval = SanitizeFinite(state.ThinkInterval, defaultThink, 0.10f, 30f);
            FirstWaveSeconds = SanitizeFinite(state.FirstWaveSeconds, defaultFirstWave, 0f, 3600f);
            _timer = SanitizeFinite(state.Timer, ThinkInterval, 0f, ThinkInterval * 4f);
            _attackThreshold = Math.Max(6, Math.Min(46, state.AttackThreshold));
            _attacking = state.Attacking;
            _defendPoint = IsFinite(state.DefendPoint) ? state.DefendPoint : Vec2.Zero;
            _defendUntil = SanitizeFinite(state.DefendUntil, -1f, -999f, 1e7f);
            _defendPriority = Math.Max(0, state.DefendPriority);
            _creepCampTarget = state.CreepCampTarget;
            _relayTargetId = state.RelayTargetId;
            _eventCursor = Math.Max(0, state.EventCursor);
            _tacticalEventCursor = Math.Max(0, state.TacticalEventCursor);
            _lastEventSeq = 0;
            _lastTacticalEventSeq = 0;
            _lastUnseenAmbushTime = SanitizeFinite(state.LastUnseenAmbushTime, -999f, -999f, 1e7f);
            _nextOrbitalAllowedTime = SanitizeFinite(state.NextOrbitalAllowedTime, defaultOrbital, 0f, 1e7f);
            _nextWaveConfigTime = SanitizeFinite(state.NextWaveConfigTime, 0f, 0f, 1e7f);
            _recentHitAttackers.Clear();
            _recentOrbitalImpacts.Clear();
            _recentHazardImpacts.Clear();
            _stalledBuildingSince.Clear();
            _lastBuildProgress.Clear();
        }

        public void Tick(float dt)
        {
            if (!IsFinite(dt) || dt < 0f) return;
            if (_sim.IsOver || _sim.Winner != SquadFaction.Neutral || Me.Defeated) return;
            ScanEvents();
            _timer -= dt;
            if (_timer > 0f) return;
            _timer = ThinkInterval;
            Think();
        }

        private void ScanTacticalImpacts()
        {
            var tevs = _sim.TacticalEvents;
            if (tevs.Count == 0)
            {
                _tacticalEventCursor = 0;
            }
            else if (tevs[tevs.Count - 1].Seq > 0)
            {
                if (tevs[tevs.Count - 1].Seq > _lastTacticalEventSeq)
                {
                    int start;
                    if (_tacticalEventCursor > 0 && _tacticalEventCursor < tevs.Count
                        && tevs[_tacticalEventCursor - 1].Seq <= _lastTacticalEventSeq
                        && tevs[_tacticalEventCursor].Seq > _lastTacticalEventSeq)
                    {
                        start = _tacticalEventCursor;
                    }
                    else
                    {
                        int j = tevs.Count - 1;
                        while (j >= 0 && tevs[j].Seq > _lastTacticalEventSeq) j--;
                        start = j + 1;
                    }
                    for (int i = start; i < tevs.Count; i++)
                    {
                        var te = tevs[i];
                        if (te.Seq > _lastTacticalEventSeq) _lastTacticalEventSeq = te.Seq;
                        if (te.Type == SquadTacticalEventType.OrbitalStrikeImpact && SquadBattleSim.AreEnemies(Faction, te.Faction))
                        {
                            _recentOrbitalImpacts.Add(new RecentWorldImpact
                            {
                                Point = te.Point,
                                Radius = Math.Max(2f, te.Radius),
                                Time = _sim.Time
                            });
                        }
                        else if (te.Type == SquadTacticalEventType.BiomeHazardStrike)
                        {
                            _recentHazardImpacts.Add(new RecentWorldImpact
                            {
                                Point = te.Point,
                                Radius = Math.Max(2f, te.Radius),
                                Time = _sim.Time
                            });
                        }
                    }
                }
                _tacticalEventCursor = tevs.Count;
            }
            else
            {
                if (_tacticalEventCursor > tevs.Count) _tacticalEventCursor = 0;
                for (int i = _tacticalEventCursor; i < tevs.Count; i++)
                {
                    var te = tevs[i];
                    if (te.Type == SquadTacticalEventType.OrbitalStrikeImpact && SquadBattleSim.AreEnemies(Faction, te.Faction))
                    {
                        _recentOrbitalImpacts.Add(new RecentWorldImpact
                        {
                            Point = te.Point,
                            Radius = Math.Max(2f, te.Radius),
                            Time = _sim.Time
                        });
                    }
                    else if (te.Type == SquadTacticalEventType.BiomeHazardStrike)
                    {
                        _recentHazardImpacts.Add(new RecentWorldImpact
                        {
                            Point = te.Point,
                            Radius = Math.Max(2f, te.Radius),
                            Time = _sim.Time
                        });
                    }
                }
                _tacticalEventCursor = tevs.Count;
            }

            for (int i = _recentOrbitalImpacts.Count - 1; i >= 0; i--)
                if (_sim.Time - _recentOrbitalImpacts[i].Time > 1.5f) _recentOrbitalImpacts.RemoveAt(i);
            for (int i = _recentHazardImpacts.Count - 1; i >= 0; i--)
                if (_sim.Time - _recentHazardImpacts[i].Time > 1.5f) _recentHazardImpacts.RemoveAt(i);
        }

        private bool MatchesImpactList(List<RecentWorldImpact> impacts, Vec2 pos, float extraRadius)
        {
            for (int i = 0; i < impacts.Count; i++)
            {
                float r = impacts[i].Radius + extraRadius;
                if (Vec2.SqrDistance(pos, impacts[i].Point) <= r * r)
                    return true;
            }
            return false;
        }

        private void ScanEvents()
        {
            if (_sim.Time >= _defendUntil)
                _defendPriority = 0;

            _staleAttackersScratch.Clear();
            foreach (var kv in _recentHitAttackers)
            {
                if (_sim.Time - kv.Value > 6f) _staleAttackersScratch.Add(kv.Key);
            }
            for (int i = 0; i < _staleAttackersScratch.Count; i++)
                _recentHitAttackers.Remove(_staleAttackersScratch[i]);

            ScanTacticalImpacts();

            var evs = _sim.Events;
            if (evs.Count == 0)
            {
                _eventCursor = 0;
                return;
            }

            int start;
            if (evs[evs.Count - 1].Seq > 0)
            {
                if (evs[evs.Count - 1].Seq <= _lastEventSeq)
                {
                    _eventCursor = evs.Count;
                    return;
                }
                if (_eventCursor > 0 && _eventCursor < evs.Count
                    && evs[_eventCursor - 1].Seq <= _lastEventSeq
                    && evs[_eventCursor].Seq > _lastEventSeq)
                {
                    start = _eventCursor;
                }
                else
                {
                    int j = evs.Count - 1;
                    while (j >= 0 && evs[j].Seq > _lastEventSeq) j--;
                    start = j + 1;
                }
            }
            else
            {
                if (_eventCursor > evs.Count) _eventCursor = 0;
                start = _eventCursor;
            }

            for (int i = start; i < evs.Count; i++)
            {
                var ev = evs[i];
                if (ev.Seq > _lastEventSeq) _lastEventSeq = ev.Seq;
                if (ev.Type == SquadEventType.Cast && ev.Text == "orbital_strike_impact" && SquadBattleSim.AreEnemies(Faction, ev.Faction))
                {
                    _recentOrbitalImpacts.Add(new RecentWorldImpact
                    {
                        Point = ev.Point,
                        Radius = SquadBattleSim.OrbitalStrikeRadius,
                        Time = _sim.Time
                    });
                    continue;
                }

                if (ev.Type == SquadEventType.Hit && ev.Faction == Faction)
                {
                    var victim = _sim.Get(ev.TargetId);
                    var src = ev.SourceId != 0 ? _sim.Get(ev.SourceId) : null;
                    bool isRelevantVictim = victim != null && (victim.IsBuilding || victim.IsWorker || victim.IsHero || (victim.IsUnitLike && !victim.IsWaveUnit));
                    if (!isRelevantVictim) continue;

                    bool isOrbital = false;
                    bool isHostile = false;
                    bool srcVisible = false;
                    if (src == null)
                    {
                        // Nao confunde veneno residual ou perigo ambiental com ataque orbital inimigo.
                        float vRad = victim.Radius;
                        if (MatchesImpactList(_recentOrbitalImpacts, ev.Point, vRad))
                        {
                            isOrbital = true;
                        }
                        else if (MatchesImpactList(_recentHazardImpacts, ev.Point, vRad))
                        {
                            continue;
                        }
                        else
                        {
                            continue;
                        }
                    }
                    else
                    {
                        isHostile = src.Faction != SquadFaction.Neutral && src.Faction != Faction;
                        if (!isHostile) continue;
                        srcVisible = _sim.IsVisibleTo(Faction, src);
                        if (srcVisible)
                            _recentHitAttackers[src.Id] = _sim.Time;
                        else
                            _lastUnseenAmbushTime = _sim.Time;
                    }

                    int priority = EvaluateThreatPriority(victim, src, srcVisible, ev.Point, isOrbital);
                    if (priority <= 0) continue;

                    bool activeDefense = _sim.Time < _defendUntil;
                    if (!activeDefense || priority > _defendPriority)
                    {
                        _defendPoint = ev.Point;
                        _defendUntil = _sim.Time + 12f;
                        _defendPriority = priority;
                    }
                }
            }
            _eventCursor = evs.Count;
        }

        private int EvaluateThreatPriority(SquadEntity victim, SquadEntity src, bool srcVisible, Vec2 hitPoint, bool isOrbital)
        {
            if (isOrbital)
            {
                if (victim.IsBuilding || victim.IsWorker || victim.IsHero) return 3;
                return _recentHitAttackers.Count >= 2 ? 2 : 0;
            }

            if (victim.IsBuilding)
            {
                bool criticalBuilding = victim.IsPrimaryCitadel
                    || (victim.Building != null && (victim.Building.IsMain || victim.Building.AttackDamage > 0));
                return criticalBuilding ? 3 : 2;
            }

            bool nearOwnedBuilding = IsNearOwnedBuilding(victim.Pos, 28f);
            int nearbyHostiles = CountVisibleHostilesNear(hitPoint, 14f);
            bool visibleHeroAttacker = srcVisible && src != null && src.IsHero;

            if (victim.IsWorker)
            {
                if (nearbyHostiles >= 2 || visibleHeroAttacker || _recentHitAttackers.Count >= 2) return 3;
                // Poke isolado em trabalhador longe do centro nao deve derrubar um cerco em andamento.
                return nearOwnedBuilding ? 2 : 0;
            }

            // Nao deixa um unico batedor inimigo puxar o exercito inteiro ao atingir uma tropa isolada
            if (nearbyHostiles >= 2 || _recentHitAttackers.Count >= 2)
                return nearOwnedBuilding ? 3 : 2;
            if (nearOwnedBuilding && visibleHeroAttacker)
                return 2;
            return 0;
        }

        private bool IsNearOwnedBuilding(Vec2 pos, float maxDist)
        {
            float maxSq = maxDist * maxDist;
            for (int i = 0; i < _sim.Entities.Count; i++)
            {
                var e = _sim.Entities[i];
                if (e.Alive && e.IsBuilding && e.Faction == Faction && Vec2.SqrDistance(e.Pos, pos) <= maxSq)
                    return true;
            }
            return false;
        }

        private int CountVisibleHostilesNear(Vec2 pos, float radius)
        {
            float rSq = radius * radius;
            int count = 0;
            for (int i = 0; i < _sim.Entities.Count; i++)
            {
                var e = _sim.Entities[i];
                if (!e.Alive || !e.IsUnitLike || e.Faction == SquadFaction.Neutral || !SquadBattleSim.AreEnemies(Faction, e.Faction))
                    continue;
                if (!_sim.IsVisibleTo(Faction, e)) continue;
                if (Vec2.SqrDistance(e.Pos, pos) <= rSq) count++;
            }
            return count;
        }

        /// <summary>Chamado quando o consumidor limpa <see cref="SquadBattleSim.Events"/>.</summary>
        public void OnEventsCleared() => _eventCursor = 0;

        public void Think()
        {
            if (_sim.IsOver || _sim.Winner != SquadFaction.Neutral || Me.Defeated) return;
            bool tutorialHold = IsTutorialHoldActive();
            var main = FindMain();
            ManageWorkers(main, tutorialHold);
            if (!tutorialHold)
            {
                TryCancelStalledConstructions();
                TryRepairBuildings(main);
                if (main != null) MacroBuild(main);
                else TryRebuildMain();
                UpgradeBaseStructures();
                TrainArmy();
                Research();
                ConfigureWaveConfig(main);
                TryCallAiOrbitalStrike();
            }
            CommandArmy(main);
        }

        private static readonly SquadStructureBranch[] AiUpgradeOrder =
        {
            SquadStructureBranch.MineRefinery,
            SquadStructureBranch.GroundBarracks,
            SquadStructureBranch.Tower,
            SquadStructureBranch.MonsterDen,
            SquadStructureBranch.ShipHangar,
            SquadStructureBranch.Forge,
            SquadStructureBranch.Sanctum,
            SquadStructureBranch.SupplyPylon,
            SquadStructureBranch.Citadel,
            SquadStructureBranch.GeneralAltar,
        };

        private void UpgradeBaseStructures()
        {
            if (!_sim.IsPlanetaryConquestMode) return;
            int minReserve = Difficulty == SquadAiDifficulty.Easy ? 380 : Difficulty == SquadAiDifficulty.Hard ? 160 : 260;
            int postMinReserve = Difficulty == SquadAiDifficulty.Easy ? 180 : Difficulty == SquadAiDifficulty.Hard ? 80 : 120;
            int postMetReserve = Difficulty == SquadAiDifficulty.Easy ? 60 : Difficulty == SquadAiDifficulty.Hard ? 25 : 40;
            if (Me.Minerals < minReserve) return;

            bool enemyHasCosmic = HasEnemyWithLayer(SquadAltitudeLayer.Cosmic);

            SquadStructureBranch bestBranch = SquadStructureBranch.None;
            int bestScore = int.MinValue;
            foreach (var br in AiUpgradeOrder)
            {
                int lv = Me.GetStructureLevel(br);
                if (lv >= SquadStructureUpgradeRules.MaxLevel) continue;
                if (Difficulty == SquadAiDifficulty.Easy && lv >= 3 && _sim.Time < 360f) continue;
                if (_sim.CanUpgradeStructure(Faction, br) != SquadCommandResult.Ok) continue;
                var upSpec = SquadStructureUpgradeRules.GetUpgradeSpec(Me, br);
                if (Me.Minerals - upSpec.CostMinerals < postMinReserve || Me.Metals - upSpec.CostMetals < postMetReserve) continue;

                int score = (SquadStructureUpgradeRules.MaxLevel - lv) * 10;
                // Prioridade maxima: Torre Nv.4+ quando o inimigo ja opera unidades Cosmicas
                if (br == SquadStructureBranch.Tower && enemyHasCosmic && lv < SquadStructureUpgradeRules.TowerAntiCosmicLevel)
                    score += Difficulty == SquadAiDifficulty.Hard ? 95 : 80;
                // Prioridade alta: Hangar/Doca Nv.3+ para desbloquear esquadra Cosmica propria
                if (br == SquadStructureBranch.ShipHangar && lv < 3)
                    score += Difficulty == SquadAiDifficulty.Hard ? 50 : Difficulty == SquadAiDifficulty.Easy ? 15 : 30;
                // Quando em upkeep alto, economia/refinaria vale mais
                if (_sim.UpkeepEnabled && Me.SupplyUsed > 50 && br == SquadStructureBranch.MineRefinery)
                    score += 25;

                if (score > bestScore)
                {
                    bestScore = score;
                    bestBranch = br;
                }
            }
            if (bestBranch != SquadStructureBranch.None)
            {
                if (_sim.TryUpgradeStructure(Faction, bestBranch) == SquadCommandResult.Ok)
                {
                    var order = _sim.GetStructureUpgradeOrder(Faction, bestBranch);
                    if (order != null)
                        Log($"inicia evolução {bestBranch} Nv.{order.TargetLevel} ({Math.Max(1, (int)Math.Ceiling(Math.Max(0f, order.TotalSeconds)))}s)");
                    else
                        Log($"inicia evolução {bestBranch} Nv.{Math.Min(SquadStructureUpgradeRules.MaxLevel, Me.GetStructureLevel(bestBranch) + 1)}");
                }
            }
        }

        private bool HasEnemyWithLayer(SquadAltitudeLayer layer)
        {
            for (int i = 0; i < _sim.Entities.Count; i++)
            {
                var e = _sim.Entities[i];
                if (e.Alive && e.IsUnitLike && SquadBattleSim.AreEnemies(Faction, e.Faction) && e.Faction != SquadFaction.Neutral
                    && _sim.IsVisibleTo(Faction, e)
                    && e.EffectiveAltitudeLayer == layer)
                    return true;
            }
            return false;
        }

        private bool HasEnemyWithTag(SquadUnitTags tag)
        {
            for (int i = 0; i < _sim.Entities.Count; i++)
            {
                var e = _sim.Entities[i];
                if (e.Alive && e.IsUnitLike && SquadBattleSim.AreEnemies(Faction, e.Faction) && e.Faction != SquadFaction.Neutral
                    && _sim.IsVisibleTo(Faction, e)
                    && (e.Tags & tag) != 0)
                    return true;
            }
            return false;
        }

        private SquadEntity FindMain()
        {
            SquadEntity fallbackMain = null;
            foreach (var e in _sim.Entities)
            {
                if (e.Faction != Faction || !e.IsBuilding || !e.Alive) continue;
                if (e.IsPrimaryCitadel) return e;
                if (e.Building != null && e.Building.IsMain && fallbackMain == null) fallbackMain = e;
            }
            return fallbackMain;
        }

        private SquadEntity NearestAnyResource(Vec2 from, float maxDist)
        {
            SquadEntity best = null;
            float bd = maxDist;
            for (int i = 0; i < _sim.Entities.Count; i++)
            {
                var e = _sim.Entities[i];
                if (!e.IsResource || !e.Alive) continue;
                if (_sim.FogEnabled && !_sim.IsVisibleTo(Faction, e)) continue;
                float d = Vec2.Distance(from, e.Pos);
                if (d < bd) { bd = d; best = e; }
            }
            return best;
        }

        private List<SquadEntity> Mine(Func<SquadEntity, bool> pred)
        {
            var l = new List<SquadEntity>();
            foreach (var e in _sim.Entities) if (e.Faction == Faction && e.Alive && pred(e)) l.Add(e);
            return l;
        }

        private void Log(string s) { if (DecisionLog.Count > 200) DecisionLog.RemoveAt(0); DecisionLog.Add(_sim.Time.ToString("0") + "s " + s); }

        // ── Economia ───────────────────────────────────────────────────

        private bool HasOrganicUnitSink()
        {
            bool checkedAnyBuilding = false;
            for (int i = 0; i < _sim.Entities.Count; i++)
            {
                var e = _sim.Entities[i];
                if (!e.Alive || !e.IsBuilding || e.Faction != Faction || e.Building == null || e.Building.Trains == null || e.Building.Trains.Length == 0) continue;
                if (e.Building.IsMain || e.Building.StructureBranch == SquadStructureBranch.MineRefinery) continue;
                checkedAnyBuilding = true;
                for (int t = 0; t < e.Building.Trains.Length; t++)
                {
                    var u = SquadCatalog.Unit(e.Building.Trains[t]);
                    if (u != null && u.Role != SquadUnitRole.Worker && u.CostOrganic > 0) return true;
                }
            }
            if (!checkedAnyBuilding)
            {
                var brk = SquadCatalog.Building(SquadCatalog.BarracksOf(Faction));
                if (brk?.Trains != null)
                {
                    for (int t = 0; t < brk.Trains.Length; t++)
                    {
                        var u = SquadCatalog.Unit(brk.Trains[t]);
                        if (u != null && u.Role != SquadUnitRole.Worker && u.CostOrganic > 0) return true;
                    }
                }
            }
            return false;
        }

        private bool HasResourceNearAnyBase(List<SquadEntity> bases, Vec2 fallbackOrigin, PlanetResourceType type, float maxDist)
        {
            if (bases != null && bases.Count > 0)
            {
                for (int b = 0; b < bases.Count; b++)
                    if (_sim.NearestResource(bases[b].Pos, type, maxDist) != null)
                        return true;
                return false;
            }
            return _sim.NearestResource(fallbackOrigin, type, maxDist) != null;
        }

        private SquadEntity PickLeastSaturatedNode(Vec2 from, PlanetResourceType type, float maxDist, Dictionary<int, int> workersPerNode)
        {
            SquadEntity best = null;
            float bestScore = float.MaxValue;
            for (int i = 0; i < _sim.Entities.Count; i++)
            {
                var e = _sim.Entities[i];
                if (!e.IsResource || !e.Alive || e.ResourceType != type) continue;
                if (_sim.FogEnabled && !_sim.IsVisibleTo(Faction, e)) continue;
                float d = Vec2.Distance(from, e.Pos);
                if (d > maxDist) continue;
                workersPerNode.TryGetValue(e.Id, out int assigned);
                float score = d + assigned * 12f;
                if (score < bestScore)
                {
                    bestScore = score;
                    best = e;
                }
            }
            return best;
        }

        private SquadEntity PickLeastSaturatedNodeNearBases(List<SquadEntity> bases, Vec2 fallbackOrigin, PlanetResourceType type, float maxDist, Dictionary<int, int> workersPerNode)
        {
            if (bases == null || bases.Count == 0)
                return PickLeastSaturatedNode(fallbackOrigin, type, maxDist, workersPerNode);

            SquadEntity best = null;
            float bestScore = float.MaxValue;
            for (int i = 0; i < _sim.Entities.Count; i++)
            {
                var e = _sim.Entities[i];
                if (!e.IsResource || !e.Alive || e.ResourceType != type) continue;
                if (_sim.FogEnabled && !_sim.IsVisibleTo(Faction, e)) continue;
                float minDist = float.MaxValue;
                for (int b = 0; b < bases.Count; b++)
                {
                    float d = Vec2.Distance(bases[b].Pos, e.Pos);
                    if (d < minDist) minDist = d;
                }
                if (minDist > maxDist) continue;
                workersPerNode.TryGetValue(e.Id, out int assigned);
                float score = minDist + assigned * 12f;
                if (score < bestScore)
                {
                    bestScore = score;
                    best = e;
                }
            }
            return best;
        }

        private static SquadEntity NearestBaseTo(List<SquadEntity> bases, Vec2 pos)
        {
            SquadEntity best = null;
            float bd = float.MaxValue;
            for (int i = 0; i < bases.Count; i++)
            {
                float d = Vec2.Distance(bases[i].Pos, pos);
                if (d < bd) { bd = d; best = bases[i]; }
            }
            return best;
        }

        private PlanetResourceType? ResolveGatherType(SquadEntity w, SquadEntity aliveNode)
        {
            if (w.Order.Type == SquadOrderType.ReturnCargo && w.Carry > 0)
                return w.CarryType;
            if (aliveNode != null)
                return aliveNode.ResourceType;
            if (w.Carry > 0)
                return w.CarryType;
            if (w.HasLastGatherPos)
                return w.LastGatherType;
            return null;
        }

        private static void AdjustNodeCount(Dictionary<int, int> workersPerNode, int nodeId, int delta)
        {
            if (nodeId == 0) return;
            workersPerNode.TryGetValue(nodeId, out int count);
            int next = count + delta;
            if (next <= 0) workersPerNode.Remove(nodeId);
            else workersPerNode[nodeId] = next;
        }

        private void ManageWorkers(SquadEntity main, bool tutorialThrottle = false)
        {
            var workers = Mine(e => e.IsWorker);
            var bases = Mine(e => e.IsCompleteBuilding && e.Building != null && (e.Building.IsMain || e.Building.IsDropoff));

            // 1) Retira trabalhadores criticamente feridos sob fogo direto.
            if (main != null)
            {
                for (int i = 0; i < workers.Count; i++)
                {
                    var w = workers[i];
                    if (w.Hp01 < 0.35f && w.LastDamagedAt >= _sim.Time - 3.5f
                        && Vec2.Distance(w.Pos, main.Pos) > 8f
                        && CountVisibleHostilesNear(w.Pos, 10f) > 0)
                    {
                        if (w.Order.Type != SquadOrderType.Move || Vec2.Distance(w.Order.Point, main.Pos) > 6f)
                        {
                            _sim.IssueOrder(w, SquadOrder.Move(main.Pos));
                            Log("trabalhador recua");
                        }
                    }
                }
            }

            int onMinerals = 0;
            int onMetal = 0;
            int onOrganic = 0;
            var workersPerNode = new Dictionary<int, int>();
            var workersPerBase = new Dictionary<int, int>();
            foreach (var w in workers)
            {
                if (w.Order.Type != SquadOrderType.Gather && w.Order.Type != SquadOrderType.ReturnCargo) continue;
                var aliveNode = _sim.GetAlive(w.GatherNodeId);
                var nodeType = ResolveGatherType(w, aliveNode);
                if (nodeType == PlanetResourceType.Metals) onMetal++;
                else if (nodeType == PlanetResourceType.OrganicMatter) onOrganic++;
                else if (nodeType == PlanetResourceType.Minerals) onMinerals++;
                if (w.Order.Type == SquadOrderType.Gather && aliveNode != null)
                {
                    AdjustNodeCount(workersPerNode, aliveNode.Id, 1);
                    if (bases.Count > 0)
                    {
                        var nb = NearestBaseTo(bases, aliveNode.Pos);
                        if (nb != null) AdjustNodeCount(workersPerBase, nb.Id, 1);
                    }
                }
            }

            string barracksId = SquadCatalog.BarracksOf(Faction);
            bool hasBarracks = _sim.HasCompleted(Faction, barracksId);
            bool barracksStarted = hasBarracks || _sim.CountOwned(Faction, barracksId) > 0 || CountPendingBuildOrders(barracksId) > 0;
            // Coleta metal mais cedo (nao espera conclusao do quartel).
            bool hasMetalNeed = hasBarracks || barracksStarted || workers.Count >= 5 || _sim.Time >= 25f || Me.Metals < 100;
            // Opcao A: coleta organico intencionalmente apenas quando ha tropas vivas com CostOrganic > 0.
            bool hasOrganicSink = HasOrganicUnitSink();
            bool hasOrganicNeed = hasOrganicSink && (hasBarracks || barracksStarted || Me.Organic < 220 || _sim.TroopsTrained[(int)Faction] > 0);

            Vec2 searchBase = main != null ? main.Pos : (workers.Count > 0 ? workers[0].Pos : Vec2.Zero);
            bool hasMineralNode = HasResourceNearAnyBase(bases, searchBase, PlanetResourceType.Minerals, 80f);
            bool hasMetalNode = hasMetalNeed && HasResourceNearAnyBase(bases, searchBase, PlanetResourceType.Metals, 80f);
            bool hasOrganicNode = hasOrganicNeed && HasResourceNearAnyBase(bases, searchBase, PlanetResourceType.OrganicMatter, 80f);

            int desiredMetal = 0;
            if (hasMetalNode)
            {
                if (!hasBarracks && workers.Count < 7) desiredMetal = 1;
                else if (workers.Count >= 14) desiredMetal = Me.Metals < 100 ? 5 : 4;
                else desiredMetal = Me.Metals < 80 ? 3 : 2;
                desiredMetal = Math.Min(desiredMetal, Math.Max(1, workers.Count / 3));
            }

            int desiredOrganic = 0;
            if (hasOrganicNode)
            {
                if (Me.Organic < 80) desiredOrganic = workers.Count >= 10 ? 3 : 2;
                else if (Me.Organic < 220) desiredOrganic = workers.Count >= 14 ? 3 : 2;
                else if (Me.Organic < 480) desiredOrganic = 1;
                else desiredOrganic = 0;
                desiredOrganic = Math.Min(desiredOrganic, Math.Max(1, workers.Count / 4));
            }

            foreach (var w in workers)
            {
                if (w.Order.Type != SquadOrderType.None && w.Order.Type != SquadOrderType.Stop) continue;
                PlanetResourceType type;
                if (hasMineralNode && onMinerals < 2) type = PlanetResourceType.Minerals;
                else if (hasOrganicNode && onOrganic < 1 && Me.Organic < 120) type = PlanetResourceType.OrganicMatter;
                else if (hasMetalNode && onMetal < desiredMetal) type = PlanetResourceType.Metals;
                else if (hasOrganicNode && onOrganic < desiredOrganic) type = PlanetResourceType.OrganicMatter;
                else type = PlanetResourceType.Minerals;

                Vec2 origin = main != null ? main.Pos : w.Pos;
                var node = PickLeastSaturatedNodeNearBases(bases, origin, type, 42f, workersPerNode)
                    ?? PickLeastSaturatedNodeNearBases(bases, origin, type, 80f, workersPerNode)
                    ?? NearestAnyResource(origin, 80f)
                    ?? NearestAnyResource(w.Pos, 120f);
                if (node != null)
                {
                    _sim.IssueOrder(w, SquadOrder.Gather(node.Id));
                    AdjustNodeCount(workersPerNode, node.Id, 1);
                    if (node.ResourceType == PlanetResourceType.Metals) onMetal++;
                    else if (node.ResourceType == PlanetResourceType.OrganicMatter) onOrganic++;
                    else onMinerals++;
                }
            }

            // Rebalanceamento de trabalhadores saturados (apenas sem carga em transito)
            bool TryReassign(SquadEntity w, PlanetResourceType targetType, ref int srcCounter, ref int dstCounter)
            {
                var targetNode = PickLeastSaturatedNodeNearBases(bases, searchBase, targetType, 80f, workersPerNode);
                if (targetNode == null || targetNode.Id == w.GatherNodeId) return false;
                AdjustNodeCount(workersPerNode, w.GatherNodeId, -1);
                _sim.IssueOrder(w, SquadOrder.Gather(targetNode.Id));
                AdjustNodeCount(workersPerNode, targetNode.Id, 1);
                srcCounter--;
                dstCounter++;
                return true;
            }

            if (hasMineralNode)
            {
                foreach (var w in workers)
                {
                    if (w.Order.Type != SquadOrderType.Gather || w.Carry > 0) continue;
                    var aliveNode = _sim.GetAlive(w.GatherNodeId);
                    var nodeType = ResolveGatherType(w, aliveNode);
                    if (nodeType == PlanetResourceType.Metals && (onMetal > desiredMetal || (onMinerals == 0 && onMetal > 1)))
                        TryReassign(w, PlanetResourceType.Minerals, ref onMetal, ref onMinerals);
                    else if (nodeType == PlanetResourceType.OrganicMatter && (onOrganic > desiredOrganic || (onMinerals == 0 && onOrganic > 1)))
                        TryReassign(w, PlanetResourceType.Minerals, ref onOrganic, ref onMinerals);
                }
            }

            if (hasMetalNode && onMetal == 0 && onMinerals > 3)
            {
                foreach (var w in workers)
                {
                    if (w.Order.Type != SquadOrderType.Gather || w.Carry > 0) continue;
                    var nodeType = ResolveGatherType(w, _sim.GetAlive(w.GatherNodeId));
                    if (nodeType == PlanetResourceType.Minerals && TryReassign(w, PlanetResourceType.Metals, ref onMinerals, ref onMetal))
                        break;
                }
            }

            if (hasOrganicNode && onOrganic < desiredOrganic && onMinerals > (Me.Organic < 80 ? 3 : 4))
            {
                foreach (var w in workers)
                {
                    if (w.Order.Type != SquadOrderType.Gather || w.Carry > 0) continue;
                    var nodeType = ResolveGatherType(w, _sim.GetAlive(w.GatherNodeId));
                    if (nodeType == PlanetResourceType.Minerals && TryReassign(w, PlanetResourceType.OrganicMatter, ref onMinerals, ref onOrganic))
                        break;
                }
            }

            // Transfere excesso de trabalhadores de uma base lotada para uma expansao concluida ociosa (1 por ciclo).
            bool transferred = false;
            if (bases.Count >= 2)
            {
                SquadEntity underBase = null;
                int underCount = int.MaxValue;
                SquadEntity overBase = null;
                int overCount = 0;
                for (int i = 0; i < bases.Count; i++)
                {
                    var b = bases[i];
                    workersPerBase.TryGetValue(b.Id, out int cnt);
                    bool hasLocalNode = _sim.NearestResource(b.Pos, PlanetResourceType.Minerals, 32f) != null
                        || _sim.NearestResource(b.Pos, PlanetResourceType.Metals, 32f) != null
                        || (hasOrganicSink && _sim.NearestResource(b.Pos, PlanetResourceType.OrganicMatter, 32f) != null);
                    if (hasLocalNode && cnt < underCount) { underCount = cnt; underBase = b; }
                    if (cnt > overCount) { overCount = cnt; overBase = b; }
                }

                if (underBase != null && overBase != null && underBase.Id != overBase.Id && overCount >= underCount + 3 && overCount >= 6)
                {
                    var dstNode = PickLeastSaturatedNode(underBase.Pos, PlanetResourceType.Minerals, 32f, workersPerNode)
                        ?? PickLeastSaturatedNode(underBase.Pos, PlanetResourceType.Metals, 32f, workersPerNode)
                        ?? (hasOrganicSink ? PickLeastSaturatedNode(underBase.Pos, PlanetResourceType.OrganicMatter, 32f, workersPerNode) : null);
                    if (dstNode != null)
                    {
                        for (int i = 0; i < workers.Count; i++)
                        {
                            var w = workers[i];
                            if (w.Order.Type != SquadOrderType.Gather || w.Carry > 0) continue;
                            var curNode = _sim.GetAlive(w.GatherNodeId);
                            if (curNode == null || !curNode.IsResource) continue;
                            var wBase = NearestBaseTo(bases, curNode.Pos);
                            if (wBase == null || wBase.Id != overBase.Id) continue;
                            AdjustNodeCount(workersPerNode, curNode.Id, -1);
                            _sim.IssueOrder(w, SquadOrder.Gather(dstNode.Id));
                            AdjustNodeCount(workersPerNode, dstNode.Id, 1);
                            Log("transfere trabalhador para expansão");
                            transferred = true;
                            break;
                        }
                    }
                }
            }

            // Espalha no maximo 1 trabalhador por ciclo de um no lotado (>=4) para outro do mesmo tipo com folga
            if (!transferred)
            {
                foreach (var w in workers)
                {
                    if (w.Order.Type != SquadOrderType.Gather || w.Carry > 0) continue;
                    var curNode = _sim.GetAlive(w.GatherNodeId);
                    if (curNode == null || !curNode.IsResource) continue;
                    workersPerNode.TryGetValue(curNode.Id, out int curCount);
                    if (curCount < 4) continue;
                    var alt = PickLeastSaturatedNodeNearBases(bases, searchBase, curNode.ResourceType, 45f, workersPerNode);
                    if (alt == null || alt.Id == curNode.Id) continue;
                    workersPerNode.TryGetValue(alt.Id, out int altCount);
                    if (altCount <= curCount - 2)
                    {
                        AdjustNodeCount(workersPerNode, curNode.Id, -1);
                        _sim.IssueOrder(w, SquadOrder.Gather(alt.Id));
                        AdjustNodeCount(workersPerNode, alt.Id, 1);
                        break;
                    }
                }
            }

            string workerId = SquadCatalog.WorkerOf(Faction);
            int queuedWorkers = 0;
            foreach (var e in _sim.Entities)
            {
                if (e.Faction != Faction || !e.IsBuilding || !e.Alive) continue;
                for (int q = 0; q < e.Production.Count; q++)
                    if (!e.Production[q].IsUpgrade && e.Production[q].Id == workerId)
                        queuedWorkers++;
            }
            int workerCap = tutorialThrottle ? Math.Min(TargetWorkers, 6) : TargetWorkers;
            if (workers.Count + queuedWorkers < workerCap)
            {
                foreach (var b in Mine(e => e.IsCompleteBuilding
                    && e.Production.Count == 0
                    && e.Building != null
                    && (e.Building.IsMain || e.Building.StructureBranch == SquadStructureBranch.MineRefinery)))
                {
                    if (workers.Count + queuedWorkers >= workerCap) break;
                    if (b.Building.Trains == null || b.Building.Trains.Length == 0) continue;
                    if (_sim.TryTrainSilently(b, workerId))
                    {
                        queuedWorkers++;
                        Log(b.Building.StructureBranch == SquadStructureBranch.MineRefinery ? "treina trabalhador (refinaria)" : "treina trabalhador");
                    }
                }
            }
        }

        private bool HasWorkerWorkingOnSite(SquadEntity b)
        {
            for (int i = 0; i < _sim.Entities.Count; i++)
            {
                var w = _sim.Entities[i];
                if (!w.Alive || !w.IsWorker || w.Faction != Faction) continue;
                if (w.Order.Type == SquadOrderType.Repair && w.Order.TargetId == b.Id) return true;
                if (w.Order.Type == SquadOrderType.Build && w.Order.BuildingId == b.DefId && Vec2.Distance(w.Order.Point, b.Pos) <= 2.5f) return true;
            }
            return false;
        }

        private int CountWorkersRepairing(int buildingId)
        {
            int n = 0;
            for (int i = 0; i < _sim.Entities.Count; i++)
            {
                var w = _sim.Entities[i];
                if (w.Alive && w.IsWorker && w.Faction == Faction && w.Order.Type == SquadOrderType.Repair && w.Order.TargetId == buildingId)
                    n++;
            }
            return n;
        }

        private void TryCancelStalledConstructions()
        {
            _staleBuildingsScratch.Clear();
            foreach (var kv in _stalledBuildingSince)
            {
                var e = _sim.GetAlive(kv.Key);
                if (e == null || !e.IsBuilding || !e.UnderConstruction || e.Faction != Faction)
                    _staleBuildingsScratch.Add(kv.Key);
            }
            for (int i = 0; i < _staleBuildingsScratch.Count; i++)
            {
                int id = _staleBuildingsScratch[i];
                _stalledBuildingSince.Remove(id);
                _lastBuildProgress.Remove(id);
            }

            int mainCount = _sim.CountOwned(Faction, SquadCatalog.MainOf(Faction));
            float stallLimit = Me.Minerals < 120 ? StalledCancelBrokeSeconds : StalledCancelSeconds;

            for (int i = _sim.Entities.Count - 1; i >= 0; i--)
            {
                var b = _sim.Entities[i];
                if (!b.Alive || !b.IsBuilding || !b.UnderConstruction || b.Faction != Faction || b.Building == null) continue;

                // Emergencia 1: obra prestes a ser destruida sob ataque intenso (reembolsa 75%).
                bool canCancelMain = !b.IsPrimaryCitadel || mainCount >= 2;
                if (canCancelMain && b.Hp01 < 0.25f && b.BuildProgress < 0.70f && CountVisibleHostilesNear(b.Pos, 10f) >= 2)
                {
                    if (_sim.CancelConstruction(b, Faction, 0.75f) == SquadCommandResult.Ok)
                    {
                        _stalledBuildingSince.Remove(b.Id);
                        _lastBuildProgress.Remove(b.Id);
                        Log("cancela obra sob fogo (" + b.NamePt + ")");
                        continue;
                    }
                }

                // Emergencia 2: obra parada sem progresso nem construtor.
                bool activeWorker = HasWorkerWorkingOnSite(b);
                if (!_lastBuildProgress.TryGetValue(b.Id, out float prevProg) || b.BuildProgress > prevProg + 0.005f || activeWorker)
                {
                    _lastBuildProgress[b.Id] = b.BuildProgress;
                    if (activeWorker) _stalledBuildingSince.Remove(b.Id);
                    else if (!_stalledBuildingSince.ContainsKey(b.Id)) _stalledBuildingSince[b.Id] = _sim.Time;
                    continue;
                }

                if (canCancelMain && _stalledBuildingSince.TryGetValue(b.Id, out float stalledAt) && _sim.Time - stalledAt >= stallLimit)
                {
                    if (_sim.CancelConstruction(b, Faction, 0.75f) == SquadCommandResult.Ok)
                    {
                        _stalledBuildingSince.Remove(b.Id);
                        _lastBuildProgress.Remove(b.Id);
                        Log("cancela obra travada (" + b.NamePt + ")");
                    }
                }
            }
        }

        private void TryRepairBuildings(SquadEntity main)
        {
            var workers = Mine(e => e.IsWorker);
            if (workers.Count == 0) return;

            float repairHpThreshold = Difficulty == SquadAiDifficulty.Easy ? 0.65f : Difficulty == SquadAiDifficulty.Hard ? 0.90f : 0.80f;
            SquadEntity target = null;
            int bestScore = int.MinValue;

            for (int i = 0; i < _sim.Entities.Count; i++)
            {
                var b = _sim.Entities[i];
                if (!b.Alive || !b.IsBuilding || b.Faction != Faction || b.Building == null) continue;

                bool needsResume = b.UnderConstruction && !HasWorkerWorkingOnSite(b);
                bool needsRepair = !b.UnderConstruction && b.Hp01 < repairHpThreshold
                    && Me.Minerals >= 40 && (b.Building.CostMetals == 0 || Me.Metals >= 15);
                if (!needsResume && !needsRepair) continue;

                int hostilesNear = CountVisibleHostilesNear(b.Pos, 8f);
                if (!b.UnderConstruction && hostilesNear >= 4 && b.Hp01 < 0.25f) continue;

                int maxRepairers = (b.IsPrimaryCitadel || b.Building.IsMain || b.Building.AttackDamage > 0) && hostilesNear > 0 ? 2 : 1;
                if (CountWorkersRepairing(b.Id) >= maxRepairers) continue;

                int score = (b.IsPrimaryCitadel ? 100 : b.Building.IsMain ? 85 : b.Building.AttackDamage > 0 ? 60 : 30)
                    + (needsResume ? 50 : 0)
                    + (int)((1f - b.Hp01) * 40f);
                if (score > bestScore) { bestScore = score; target = b; }
            }

            if (target == null) return;

            int gatheringCount = 0;
            for (int i = 0; i < workers.Count; i++)
                if (workers[i].Order.Type == SquadOrderType.Gather || workers[i].Order.Type == SquadOrderType.ReturnCargo)
                    gatheringCount++;

            SquadEntity bestWorker = null;
            float bestDist = float.MaxValue;
            for (int i = 0; i < workers.Count; i++)
            {
                var w = workers[i];
                if (w.Order.Type == SquadOrderType.Build || w.Order.Type == SquadOrderType.Repair || w.Order.Type == SquadOrderType.Move) continue;
                if (w.Hp01 < 0.35f) continue;
                bool isGathering = w.Order.Type == SquadOrderType.Gather || w.Order.Type == SquadOrderType.ReturnCargo;
                if (isGathering && workers.Count > 3 && gatheringCount <= 2) continue;
                float d = Vec2.Distance(w.Pos, target.Pos) + (w.Carry > 0 ? 8f : 0f) + (isGathering ? 4f : 0f);
                if (d < bestDist) { bestDist = d; bestWorker = w; }
            }

            if (bestWorker != null && _sim.OrderRepair(new[] { bestWorker.Id }, target.Id) == SquadCommandResult.Ok)
            {
                Log(target.UnderConstruction ? "retoma obra " + target.NamePt : "repara " + target.NamePt);
            }
        }

        private void TryRebuildMain()
        {
            string mainId = SquadCatalog.MainOf(Faction);
            var mainDef = SquadCatalog.Building(mainId);
            if (mainDef == null || CountPendingBuildOrders(mainId) > 0) return;
            if (Me.Minerals < mainDef.CostMinerals || Me.Metals < mainDef.CostMetals) return;

            var workers = Mine(e => e.IsWorker && e.Order.Type != SquadOrderType.Build);
            if (workers.Count == 0) return;

            Vec2 anchor = workers[0].Pos;
            bool isResAnchor = false;
            var anyBld = Mine(e => e.IsBuilding);
            if (anyBld.Count > 0)
            {
                anchor = anyBld[0].Pos;
            }
            else
            {
                var res = _sim.NearestResource(workers[0].Pos, PlanetResourceType.Minerals, 200f)
                    ?? NearestAnyResource(workers[0].Pos, 200f);
                if (res != null) { anchor = res.Pos; isResAnchor = true; }
            }

            var spot = FindBuildSpotAround(anchor, mainDef, isResAnchor ? 7f : 8f, 28f, allowNearResources: isResAnchor);
            if (!spot.HasValue) return;

            SquadEntity builder = null;
            float bd = float.MaxValue;
            for (int i = 0; i < workers.Count; i++)
            {
                var w = workers[i];
                float d = Vec2.Distance(w.Pos, spot.Value) + (w.Carry > 0 ? 6f : 0f);
                if (d < bd) { bd = d; builder = w; }
            }
            if (builder != null && _sim.OrderBuild(builder, mainId, spot.Value) == SquadCommandResult.Ok)
                Log("reconstrói base principal");
        }

        private static bool CanAffordBuilding(SquadPlayerState p, SquadBuildingDef d)
            => d != null && p.Minerals >= d.CostMinerals && p.Metals >= d.CostMetals;

        private SquadEntity PickTowerAnchor(SquadEntity main)
        {
            var mains = Mine(e => e.IsCompleteBuilding && e.Building != null && e.Building.IsMain);
            if (mains.Count <= 1) return main;

            var towers = Mine(e => e.IsBuilding && e.Building != null && e.Building.AttackDamage > 0);
            SquadEntity best = main;
            int minTowers = int.MaxValue;
            for (int i = 0; i < mains.Count; i++)
            {
                var m = mains[i];
                int nearbyTowers = 0;
                for (int t = 0; t < towers.Count; t++)
                    if (Vec2.Distance(towers[t].Pos, m.Pos) <= 28f) nearbyTowers++;
                if (_sim.Time < _defendUntil && _defendPriority >= 2 && Vec2.Distance(_defendPoint, m.Pos) <= 28f && nearbyTowers < 2)
                    return m;
                if (nearbyTowers < minTowers)
                {
                    minTowers = nearbyTowers;
                    best = m;
                }
            }
            return best;
        }

        private void MacroBuild(SquadEntity main)
        {
            var p = Me;
            string barracksId = SquadCatalog.BarracksOf(Faction);
            string supplyId = SquadCatalog.SupplyOf(Faction);
            int barracks = _sim.CountOwned(Faction, barracksId);
            int supplyUnfinished = 0;
            foreach (var e in _sim.Entities)
                if (e.Faction == Faction && e.Alive && e.IsBuilding && e.UnderConstruction && e.Building != null && e.Building.SupplyProvided > 0)
                    supplyUnfinished++;
            int pendingSupplyOrders = CountPendingBuildOrders(supplyId);

            if (p.SupplyCap < SquadCatalog.MaxSupply && p.SupplyUsed + 6 >= p.SupplyCap && supplyUnfinished + pendingSupplyOrders == 0)
            { if (TryBuild(main, supplyId)) { Log("constrói suprimento"); return; } }
            if (barracks == 0 && CountPendingBuildOrders(barracksId) == 0)
            { if (TryBuild(main, barracksId)) { Log("constrói quartel"); return; } }
            if (_sim.HasCompleted(Faction, barracksId))
            {
                if (_sim.IsPlanetaryConquestMode)
                {
                    string denId = Faction == SquadFaction.Void ? SquadConquestCatalog.VoidMonsterPit : SquadConquestCatalog.ExpMonsterDen;
                    string shipId = Faction == SquadFaction.Void ? SquadConquestCatalog.VoidShipyard : SquadConquestCatalog.ExpShipHangar;
                    string extractorId = Faction == SquadFaction.Void ? SquadConquestCatalog.VoidMineExtractor : SquadConquestCatalog.ExpMineRefinery;
                    var extractorDef = SquadCatalog.Building(extractorId);
                    var denDef = SquadCatalog.Building(denId);
                    var shipDef = SquadCatalog.Building(shipId);
                    if (extractorDef != null && _sim.CountOwned(Faction, extractorId) == 0 && CountPendingBuildOrders(extractorId) == 0
                        && CanAffordBuilding(p, extractorDef))
                    { if (TryBuild(main, extractorId)) { Log("reconstrói extrator de minérios"); return; } }
                    if (denDef != null && _sim.CountOwned(Faction, denId) == 0 && CountPendingBuildOrders(denId) == 0
                        && CanAffordBuilding(p, denDef))
                    { if (TryBuild(main, denId)) { Log("reconstrói covil de monstros"); return; } }
                    if (shipDef != null && _sim.CountOwned(Faction, shipId) == 0 && CountPendingBuildOrders(shipId) == 0
                        && CanAffordBuilding(p, shipDef))
                    { if (TryBuild(main, shipId)) { Log("reconstrói hangar/doca de naves"); return; } }
                }
                string forgeId = SquadCatalog.ForgeOf(Faction);
                var forgeDef = SquadCatalog.Building(forgeId);
                if (forgeDef != null && _sim.CountOwned(Faction, forgeId) == 0 && CountPendingBuildOrders(forgeId) == 0 && CanAffordBuilding(p, forgeDef))
                { if (TryBuild(main, forgeId)) { Log("constrói forja"); return; } }
                string sanctumId = SquadCatalog.SanctumOf(Faction);
                var sanctumDef = SquadCatalog.Building(sanctumId);
                if (sanctumDef != null && _sim.CountOwned(Faction, sanctumId) == 0 && CountPendingBuildOrders(sanctumId) == 0 && CanAffordBuilding(p, sanctumDef))
                { if (TryBuild(main, sanctumId)) { Log("constrói santuário"); return; } }
                var barracksDef = SquadCatalog.Building(barracksId);
                if (barracksDef != null && barracks < 2 && Mine(e => e.IsWorker).Count >= 10 && CanAffordBuilding(p, barracksDef) && CountPendingBuildOrders(barracksId) == 0)
                { if (TryBuild(main, barracksId)) { Log("constrói 2º quartel"); return; } }
                string towerId = SquadCatalog.TowerOf(Faction);
                var towerDef = SquadCatalog.Building(towerId);
                int desiredTowers = _sim.IsPlanetaryConquestMode
                    ? (Difficulty == SquadAiDifficulty.Hard ? 5 : Difficulty == SquadAiDifficulty.Easy ? 2 : 4)
                    : (Difficulty == SquadAiDifficulty.Hard ? 2 : 1);
                float minTowerTime = _sim.IsPlanetaryConquestMode
                    ? (Difficulty == SquadAiDifficulty.Hard ? 90f : Difficulty == SquadAiDifficulty.Easy ? 180f : 120f)
                    : 240f;
                if (towerDef != null && _sim.CountOwned(Faction, towerId) < desiredTowers && _sim.Time > minTowerTime
                    && CanAffordBuilding(p, towerDef) && CountPendingBuildOrders(towerId) == 0)
                {
                    var towerAnchor = PickTowerAnchor(main);
                    if (TryBuild(towerAnchor, towerId)) { Log("constrói torre"); return; }
                }
                // Expansao natural e macro expansoes adicionais estilo WC3/StarCraft diferenciadas por dificuldade
                string mainId = SquadCatalog.MainOf(Faction);
                var mainDef = SquadCatalog.Building(mainId);
                int mainCount = _sim.CountOwned(Faction, mainId);
                int maxMains = Difficulty == SquadAiDifficulty.Easy ? 2 : Difficulty == SquadAiDifficulty.Hard ? 4 : 3;
                float firstExpTime = Difficulty == SquadAiDifficulty.Easy ? 210f : Difficulty == SquadAiDifficulty.Hard ? 100f : 140f;
                float stepExpTime = Difficulty == SquadAiDifficulty.Easy ? 150f : Difficulty == SquadAiDifficulty.Hard ? 95f : 120f;
                float minExpandTime = mainCount < 2 ? firstExpTime : (firstExpTime + 100f) + (mainCount - 2) * stepExpTime;
                int baseExpMin = Difficulty == SquadAiDifficulty.Easy ? 600 : Difficulty == SquadAiDifficulty.Hard ? 420 : 480;
                int minExpandMinerals = Math.Max(mainDef != null ? mainDef.CostMinerals : 400, mainCount < 2 ? baseExpMin : 700 + (mainCount - 2) * 220);
                int minExpandMetals = Math.Max(mainDef != null ? mainDef.CostMetals : 0, mainCount < 2 ? 0 : 120 + (mainCount - 2) * 90);
                if (_sim.Time > minExpandTime && mainCount < maxMains
                    && p.Minerals >= minExpandMinerals && p.Metals >= minExpandMetals
                    && CountPendingBuildOrders(mainId) == 0)
                { if (TryExpandToNatural(main)) Log("expande para " + (mainCount + 1) + "ª base"); }
            }
        }

        private bool TryExpandToNatural(SquadEntity main)
        {
            var mainDef = SquadCatalog.Building(SquadCatalog.MainOf(Faction));
            if (mainDef == null || Me.Minerals < mainDef.CostMinerals || Me.Metals < mainDef.CostMetals) return false;
            var candidates = new List<(SquadEntity Node, float Dist)>();
            foreach (var e in _sim.Entities)
            {
                if (!e.IsResource || !e.Alive || e.ResourceType != PlanetResourceType.Minerals) continue;
                if (_sim.FogEnabled && !_sim.Fog.IsExplored(Faction, _sim.Grid.TileX(e.Pos.X), _sim.Grid.TileZ(e.Pos.Z))) continue;
                float d = Vec2.Distance(main.Pos, e.Pos);
                if (d < 26f || d > 135f) continue;
                bool occupiedOrHostile = false;
                foreach (var o in _sim.Entities)
                {
                    if (!o.Alive || !o.IsBuilding || o.Building == null) continue;
                    if (SquadBattleSim.AreEnemies(Faction, o.Faction) && Vec2.Distance(o.Pos, e.Pos) < 28f)
                    { occupiedOrHostile = true; break; }
                    if (o.Faction == Faction && o.Building.IsMain && Vec2.Distance(o.Pos, e.Pos) < 22f)
                    { occupiedOrHostile = true; break; }
                }
                if (occupiedOrHostile) continue;
                candidates.Add((e, d));
            }
            if (candidates.Count == 0) return false;
            candidates.Sort((x, y) => x.Dist.CompareTo(y.Dist));
            for (int c = 0; c < candidates.Count; c++)
            {
                var bestNode = candidates[c].Node;
                var towardMain = (main.Pos - bestNode.Pos).Normalized;
                for (float r = 7f; r <= 14f; r += 2f)
                {
                    for (int k = 0; k < 8; k++)
                    {
                        double a = Math.Atan2(towardMain.Z, towardMain.X) + (k - 3.5) * 0.45;
                        var p = _sim.Grid.SnapBuildingCenter(bestNode.Pos + new Vec2((float)Math.Cos(a), (float)Math.Sin(a)) * r, mainDef.FootprintTiles);
                        if (_sim.CanPlace(Faction, mainDef.Id, p) != SquadCommandResult.Ok) continue;
                        if (!HasClearance(p, mainDef.FootprintTiles) || OverlapsPendingSite(p, mainDef.FootprintTiles)) continue;
                        SquadEntity builder = null; float bd = float.MaxValue;
                        foreach (var w in Mine(e => e.IsWorker))
                        {
                            if (w.Order.Type == SquadOrderType.Build || w.Order.Type == SquadOrderType.Repair) continue;
                            float wd = Vec2.Distance(w.Pos, p);
                            if (wd < bd) { bd = wd; builder = w; }
                        }
                        if (builder != null && _sim.OrderBuild(builder, mainDef.Id, p) == SquadCommandResult.Ok)
                            return true;
                    }
                }
            }
            return false;
        }

        private int CountPendingBuildOrders(string buildingId)
        {
            int n = 0;
            foreach (var e in _sim.Entities)
            {
                if (e.Faction != Faction || !e.IsWorker || !e.Alive) continue;
                if (e.Order.Type == SquadOrderType.Build && e.Order.BuildingId == buildingId) n++;
                foreach (var q in e.Queue) if (q.Type == SquadOrderType.Build && q.BuildingId == buildingId) n++;
            }
            return n;
        }

        private bool TryBuild(SquadEntity main, string buildingId)
        {
            var d = SquadCatalog.Building(buildingId);
            if (d == null || main == null) return false;
            if (!CanAffordBuilding(Me, d)) return false;
            if (!_sim.HasCompleted(Faction, d.RequiresBuilding)) return false;
            var spot = FindBuildSpot(main, d);
            if (!spot.HasValue) return false;
            SquadEntity builder = null; float bd = float.MaxValue;
            foreach (var w in Mine(e => e.IsWorker))
            {
                if (w.Order.Type == SquadOrderType.Build || w.Order.Type == SquadOrderType.Repair) continue;
                float dist = Vec2.Distance(w.Pos, spot.Value) + (w.Carry > 0 ? 6f : 0f);
                if (dist < bd) { bd = dist; builder = w; }
            }
            if (builder == null) return false;
            return _sim.OrderBuild(builder, buildingId, spot.Value) == SquadCommandResult.Ok;
        }

        /// <summary>Espiral ao redor do centro, longe da linha de recursos (exceto refinarias) e com corredor livre.</summary>
        public Vec2? FindBuildSpot(SquadEntity main, SquadBuildingDef d)
        {
            if (main == null || d == null) return null;
            bool isDropoff = d.IsDropoff || d.StructureBranch == SquadStructureBranch.MineRefinery;
            return FindBuildSpotAround(main.Pos, d, 9f, 26f, allowNearResources: isDropoff);
        }

        private Vec2? FindBuildSpotAround(Vec2 origin, SquadBuildingDef d, float minRadius, float maxRadius, bool allowNearResources)
        {
            var mapCenter = new Vec2(_sim.Grid.WorldWidth * 0.5f, _sim.Grid.WorldHeight * 0.5f);
            var forward = (mapCenter - origin).Normalized;
            Vec2? best = null;
            float bestScore = float.MaxValue;
            for (float r = minRadius; r <= maxRadius; r += 2f)
            {
                for (int k = 0; k < 16; k++)
                {
                    double a = k * Math.PI * 2 / 16;
                    var p = _sim.Grid.SnapBuildingCenter(origin + new Vec2((float)Math.Cos(a), (float)Math.Sin(a)) * r, d.FootprintTiles);
                    if (_sim.CanPlace(Faction, d.Id, p) != SquadCommandResult.Ok) continue;
                    if (!HasClearance(p, d.FootprintTiles)) continue;
                    if (OverlapsPendingSite(p, d.FootprintTiles)) continue;
                    float minResDist = float.MaxValue;
                    bool nearRes = false;
                    for (int i = 0; i < _sim.Entities.Count; i++)
                    {
                        var e = _sim.Entities[i];
                        if (!e.Alive || !e.IsResource) continue;
                        float rd = Vec2.Distance(e.Pos, p);
                        if (rd < minResDist) minResDist = rd;
                        if (!allowNearResources && rd < d.FootprintTiles + 4.5f) { nearRes = true; break; }
                    }
                    if (nearRes) continue;
                    var dir = (p - origin).Normalized;
                    float facing = dir.X * forward.X + dir.Z * forward.Z; // torres na frente, resto ao lado
                    float score = r + (d.AttackDamage > 0 ? -facing * 10f : Math.Abs(facing) * 3f);
                    if (allowNearResources && minResDist < float.MaxValue)
                        score += minResDist * 0.4f;
                    if (score < bestScore) { bestScore = score; best = p; }
                }
                if (best.HasValue && r > Math.Max(minRadius + 5f, 14f)) break;
            }
            return best;
        }

        private bool OverlapsPendingSite(Vec2 p, int footprint)
        {
            foreach (var e in _sim.Entities)
            {
                if (e.Faction != Faction || !e.IsWorker || !e.Alive) continue;
                if (e.Order.Type == SquadOrderType.Build && Overlap(p, footprint, e.Order)) return true;
                foreach (var q in e.Queue) if (q.Type == SquadOrderType.Build && Overlap(p, footprint, q)) return true;
            }
            return false;
        }

        private static bool Overlap(Vec2 p, int footprint, SquadOrder o)
        {
            var od = SquadCatalog.Building(o.BuildingId);
            if (od == null) return false;
            float min = (footprint + od.FootprintTiles) * SquadGrid.TileSize * 0.5f + SquadGrid.TileSize;
            return Math.Abs(p.X - o.Point.X) < min && Math.Abs(p.Z - o.Point.Z) < min;
        }

        private bool HasClearance(Vec2 center, int footprint)
        {
            _sim.Grid.AnchorFor(center, footprint, out int ax, out int az);
            for (int z = az - 1; z <= az + footprint; z++)
                for (int x = ax - 1; x <= ax + footprint; x++)
                    if (!_sim.Grid.IsWalkable(x, z)) return false;
            return true;
        }

        // ── Exército ───────────────────────────────────────────────────

        private bool HasQueuedDetector()
        {
            for (int i = 0; i < _sim.Entities.Count; i++)
            {
                var e = _sim.Entities[i];
                if (!e.Alive || !e.IsBuilding || e.Faction != Faction) continue;
                for (int q = 0; q < e.Production.Count; q++)
                {
                    if (e.Production[q].IsUpgrade) continue;
                    var u = SquadCatalog.Unit(e.Production[q].Id);
                    if (u != null && (u.IsDetector || (u.Tags & SquadUnitTags.Detector) != 0)) return true;
                }
            }
            return false;
        }

        private bool HasQueuedCombatUnit()
        {
            for (int i = 0; i < _sim.Entities.Count; i++)
            {
                var e = _sim.Entities[i];
                if (!e.Alive || !e.IsBuilding || e.Faction != Faction) continue;
                for (int q = 0; q < e.Production.Count; q++)
                {
                    if (e.Production[q].IsUpgrade) continue;
                    var u = SquadCatalog.Unit(e.Production[q].Id);
                    if (u != null && u.Role != SquadUnitRole.Worker) return true;
                }
            }
            return false;
        }

        /// <summary>
        /// Verifica se ainda existe alguma unidade de combate treinável com os estoques atuais
        /// ou com veios acessíveis perto das bases. Evita deadlock tardio quando Metal/Orgânico
        /// acabam e a IA fica parada abaixo de _attackThreshold.
        /// </summary>
        private bool CanEverTrainCombatUnit(SquadEntity main)
        {
            var p = Me;
            if (p == null) return false;
            var bases = Mine(e => e.IsCompleteBuilding && e.Building != null && (e.Building.IsMain || e.Building.IsDropoff));
            var fallbackOrigin = main != null ? main.Pos : Vec2.Zero;
            bool hasMineralNode = HasResourceNearAnyBase(bases, fallbackOrigin, PlanetResourceType.Minerals, 80f);
            bool hasMetalNode = HasResourceNearAnyBase(bases, fallbackOrigin, PlanetResourceType.Metals, 80f);
            bool hasOrganicNode = HasResourceNearAnyBase(bases, fallbackOrigin, PlanetResourceType.OrganicMatter, 80f);
            bool checkedAny = false;
            for (int i = 0; i < _sim.Entities.Count; i++)
            {
                var b = _sim.Entities[i];
                if (b.Faction != Faction || !b.Alive || !b.IsCompleteBuilding || b.Building == null) continue;
                if (b.Building.Trains == null || b.Building.Trains.Length == 0) continue;
                if (b.Building.IsMain || b.Building.StructureBranch == SquadStructureBranch.MineRefinery) continue;
                for (int t = 0; t < b.Building.Trains.Length; t++)
                {
                    var u = SquadCatalog.Unit(b.Building.Trains[t]);
                    if (u == null || u.Role == SquadUnitRole.Worker) continue;
                    if (!string.IsNullOrEmpty(u.RequiresBuilding) && !_sim.HasCompleted(Faction, u.RequiresBuilding)) continue;
                    if (p.GetStructureLevel(b.Building.StructureBranch) < u.RequiredStructureLevel) continue;
                    checkedAny = true;
                    bool okMin = p.Minerals >= u.CostMinerals || hasMineralNode;
                    bool okMet = p.Metals >= u.CostMetals || hasMetalNode;
                    bool okOrg = p.Organic >= u.CostOrganic || hasOrganicNode;
                    bool okSup = p.SupplyUsed + u.Supply <= p.SupplyCap || p.SupplyCap < SquadCatalog.MaxSupply;
                    if (okMin && okMet && okOrg && okSup) return true;
                }
            }
            return !checkedAny;
        }

        private void TrainArmy()
        {
            foreach (var b in Mine(e => e.IsCompleteBuilding && e.Building != null && e.Building.Trains.Length > 0 && !e.Building.IsMain
                && e.DefId != SquadConquestCatalog.VoidMineExtractor
                && e.Building.StructureBranch != SquadStructureBranch.MineRefinery))
            {
                if (b.Production.Count >= 2) continue;
                string pick = PickUnit(b);
                if (pick != null && _sim.TryTrainSilently(b, pick)) Log("treina " + pick);
            }
        }

        private string PickUnit(SquadEntity b)
        {
            var army = Mine(e => e.IsUnitLike && !e.IsWorker && !e.IsHero && !e.IsWaveUnit);
            bool enemyHasCloaked = HasEnemyWithTag(SquadUnitTags.Cloaked);
            bool recentUnseenAmbush = _lastUnseenAmbushTime > 0f && (_sim.Time - _lastUnseenAmbushTime) <= 45f;
            bool enemyHasCosmic = HasEnemyWithLayer(SquadAltitudeLayer.Cosmic);
            bool enemyHasAir = HasEnemyWithLayer(SquadAltitudeLayer.Air);
            bool enemyHasMassive = HasEnemyWithTag(SquadUnitTags.Massive);
            bool enemyHasDivine = false;
            for (int i = 0; i < _sim.Entities.Count; i++)
            {
                var e = _sim.Entities[i];
                if (e.Alive && e.IsUnitLike && SquadBattleSim.AreEnemies(Faction, e.Faction) && e.Faction != SquadFaction.Neutral
                    && _sim.IsVisibleTo(Faction, e)
                    && e.Unit != null && e.Unit.ArmorType == SquadArmorType.Divine)
                { enemyHasDivine = true; break; }
            }

            // Respeita faixas de Upkeep quando economia esta apertada
            bool upkeepCautious = _sim.UpkeepEnabled && Me.SupplyUsed >= 48 && Me.Minerals < 280;

            bool hasDetector = false;
            int branchCount = 0;
            int melee = 0, ranged = 0, caster = 0, siege = 0;
            var targetBranch = b.Building.StructureBranch == SquadStructureBranch.MonsterDen ? SquadTroopBranch.Monster : SquadTroopBranch.AirShip;
            foreach (var u in army)
            {
                if (u.Unit == null) continue;
                if (u.Unit.IsDetector || (u.Tags & SquadUnitTags.Detector) != 0) hasDetector = true;
                if (u.IsSummoned) continue;
                if (u.Unit.Branch == targetBranch) branchCount++;
                switch (u.Unit.Role)
                {
                    case SquadUnitRole.Melee: case SquadUnitRole.Elite: melee++; break;
                    case SquadUnitRole.Ranged: ranged++; break;
                    case SquadUnitRole.Caster: caster++; break;
                    case SquadUnitRole.Siege: siege++; break;
                }
            }

            float precautionaryTime = Difficulty == SquadAiDifficulty.Hard ? 120f : Difficulty == SquadAiDifficulty.Normal ? 190f : 300f;
            if (!_sim.IsPlanetaryConquestMode) precautionaryTime += 60f;
            bool needDetector = !hasDetector && !HasQueuedDetector()
                && (enemyHasCloaked || recentUnseenAmbush || _sim.Time >= precautionaryTime);

            if (b.Building.StructureBranch == SquadStructureBranch.MonsterDen || b.Building.StructureBranch == SquadStructureBranch.ShipHangar)
            {
                int cap = targetBranch == SquadTroopBranch.AirShip ? (enemyHasCosmic ? 7 : 5) : 7;
                if (branchCount >= cap && !needDetector) return null;
            }

            string bestId = null;
            int bestScore = int.MinValue;
            int candIdx = 0;
            foreach (var id in b.Building.Trains)
            {
                int currentIdx = candIdx++;
                var u = SquadCatalog.Unit(id);
                if (u == null || u.Role == SquadUnitRole.Worker) continue;
                if (u.CostOrganic > 0 && Me.Organic < u.CostOrganic) continue;
                if (_sim.CanTrain(b, id) != SquadCommandResult.Ok) continue;
                if (upkeepCautious && u.Supply >= 4) continue;

                int score = 10 + u.RequiredStructureLevel * 4;
                if (needDetector && (u.IsDetector || (u.Tags & SquadUnitTags.Detector) != 0))
                    score += (enemyHasCloaked || recentUnseenAmbush) ? 75 : 50;
                if (enemyHasCosmic)
                {
                    if ((u.ResolveDefaultTargetLayers() & SquadAltitudeLayer.Cosmic) != 0) score += 35;
                    if (u.ResolveAltitudeLayer() == SquadAltitudeLayer.Cosmic) score += 28;
                    if (HasAbilityKind(u, SquadAbilityKind.GravityPull)) score += 50;
                }
                if (enemyHasAir && (u.ResolveDefaultTargetLayers() & SquadAltitudeLayer.Air) != 0 && u.IsRanged)
                    score += 20;
                if (enemyHasMassive && ((u.BonusVsTags & SquadUnitTags.Massive) != 0 || u.AttackType == SquadAttackType.Magic || u.AttackType == SquadAttackType.Spell))
                    score += 22;
                if (enemyHasDivine && u.AttackType == SquadAttackType.Chaos)
                    score += 45;
                if (u.AttackType == SquadAttackType.Spell || u.ArmorType == SquadArmorType.Divine)
                    score += 8;

                // Balanceamento de papeis
                if (u.Role == SquadUnitRole.Melee || u.Role == SquadUnitRole.Elite)
                    score += melee <= ranged ? 18 : 2;
                else if (u.Role == SquadUnitRole.Ranged)
                    score += ranged * 1.2f < melee ? 22 : 4;
                else if (u.Role == SquadUnitRole.Caster)
                    score += caster < Math.Max(1, army.Count / 5) ? 20 : 0;
                else if (u.Role == SquadUnitRole.Siege)
                    score += siege < Math.Max(1, army.Count / 6) ? 16 : -4;

                if (b.Building.StructureBranch == SquadStructureBranch.MonsterDen || b.Building.StructureBranch == SquadStructureBranch.ShipHangar)
                    score += ((currentIdx + branchCount + (int)(_sim.Time * 0.1f)) % 3 == 0) ? 3 : 0;

                if (score > bestScore)
                {
                    bestScore = score;
                    bestId = id;
                }
            }
            return bestId;
        }

        private static bool HasAbilityKind(SquadUnitDef u, SquadAbilityKind kind)
        {
            if (u?.UnitAbilities == null) return false;
            for (int i = 0; i < u.UnitAbilities.Length; i++)
                if (u.UnitAbilities[i] != null && u.UnitAbilities[i].Kind == kind) return true;
            return false;
        }

        private void Research()
        {
            foreach (var b in Mine(e => e.IsCompleteBuilding && e.Building != null && e.Building.Researches.Length > 0))
            {
                if (b.Production.Count > 0) continue;
                foreach (var up in b.Building.Researches)
                {
                    if (_sim.CanResearch(b, up) != SquadCommandResult.Ok) continue;
                    var d = SquadCatalog.Upgrade(up);
                    int next = Me.UpgradeLevel(up) + 1;
                    int reserve = Difficulty == SquadAiDifficulty.Easy ? 220 : Difficulty == SquadAiDifficulty.Hard ? 110 : 150;
                    SquadBattleSim.GetResearchCostAndTime(Me, d, next, out int researchMin, out _, out _);
                    if (Me.Minerals - researchMin < reserve) continue; // nao trava a producao do exercito
                    _sim.TryResearch(b, up);
                    Log("pesquisa " + up);
                    break;
                }
            }
        }

        private void ConfigureWaveConfig(SquadEntity main)
        {
            if (!_sim.IsPlanetaryConquestMode || _sim.Time < _nextWaveConfigTime) return;
            _nextWaveConfigTime = _sim.Time + (Difficulty == SquadAiDifficulty.Easy ? 40f : Difficulty == SquadAiDifficulty.Hard ? 20f : 28f);

            var cfg = Me.WaveConfig;
            cfg.AutoWavesEnabled = true;

            bool enemyHasAir = HasEnemyWithLayer(SquadAltitudeLayer.Air) || HasEnemyWithLayer(SquadAltitudeLayer.Cosmic);
            int supply = ArmySupply(Mine(e => e.IsUnitLike && !e.IsWorker && !e.IsHero && !e.IsWaveUnit));
            int mainCount = _sim.CountOwned(Faction, SquadCatalog.MainOf(Faction));
            string shipId = Faction == SquadFaction.Void ? SquadConquestCatalog.VoidShipyard : SquadConquestCatalog.ExpShipHangar;
            bool hasShipyard = _sim.HasCompleted(Faction, shipId);
            var heroes = Mine(e => e.IsHero && e.Hp01 >= 0.55f);

            SquadWavePreset desiredPreset;
            if (Difficulty == SquadAiDifficulty.Easy && _sim.Time < 220f)
                desiredPreset = SquadWavePreset.Balanced;
            else if (enemyHasAir && hasShipyard)
                desiredPreset = SquadWavePreset.AirSuperiority;
            else if (supply >= 16 && (_sim.Time > (Difficulty == SquadAiDifficulty.Hard ? 180f : 240f) || mainCount >= 2))
                desiredPreset = SquadWavePreset.Siege;
            else if (Difficulty != SquadAiDifficulty.Easy && heroes.Count > 0 && supply >= 10 && _sim.Time < 220f)
                desiredPreset = SquadWavePreset.HeroEscort;
            else if (Difficulty == SquadAiDifficulty.Hard && _sim.Time < 150f && supply >= 8)
                desiredPreset = SquadWavePreset.Rush;
            else
                desiredPreset = SquadWavePreset.Balanced;

            if (cfg.Preset != desiredPreset)
            {
                SquadTechTreeAndCounterRules.ApplyWavePreset(_sim, Faction, desiredPreset);
                Log("preset de onda: " + desiredPreset);
            }

            if (Difficulty == SquadAiDifficulty.Easy)
            {
                cfg.FocusLane = SquadLaneId.All;
            }
            else if (desiredPreset == SquadWavePreset.HeroEscort && heroes.Count > 0)
            {
                cfg.FocusLane = ClosestLaneTo(heroes[0].Pos);
            }
            else if (_attacking && _relayTargetId != 0)
            {
                SquadControlRelay relay = null;
                for (int i = 0; i < _sim.Relays.Count; i++)
                    if (_sim.Relays[i].Id == _relayTargetId) { relay = _sim.Relays[i]; break; }
                cfg.FocusLane = relay != null ? ClosestLaneTo(relay.Pos) : SquadLaneId.All;
            }
            else if (main != null && _sim.Time < _defendUntil && _defendPriority >= 2)
            {
                cfg.FocusLane = ClosestLaneTo(_defendPoint);
            }
            else
            {
                cfg.FocusLane = SquadLaneId.All;
            }
        }

        private SquadLaneId ClosestLaneTo(Vec2 pos)
        {
            float ww = Math.Max(64f, _sim.Grid.WorldWidth);
            float wh = Math.Max(64f, _sim.Grid.WorldHeight);
            float normX = pos.X / ww;
            float normZ = pos.Z / wh;
            float diag = normX - normZ;
            if (diag > 0.22f) return SquadLaneId.Bot;
            if (diag < -0.22f) return SquadLaneId.Top;
            return SquadLaneId.Mid;
        }

        private void TryCallAiOrbitalStrike()
        {
            if (!_sim.CanCallOrbitalStrike(Faction)) return;
            if (_sim.Time < _nextOrbitalAllowedTime) return;

            int minResBuffer = Difficulty == SquadAiDifficulty.Easy ? 300 : Difficulty == SquadAiDifficulty.Hard ? 120 : 200;
            int metResBuffer = Difficulty == SquadAiDifficulty.Easy ? 120 : Difficulty == SquadAiDifficulty.Hard ? 40 : 75;
            if (Me.Minerals < _sim.OrbitalStrikeCostMinerals + minResBuffer || Me.Metals < _sim.OrbitalStrikeCostMetals + metResBuffer)
                return;

            int minScore = Difficulty == SquadAiDifficulty.Easy ? 5 : Difficulty == SquadAiDifficulty.Hard ? 3 : 4;
            float strikeRad = SquadBattleSim.OrbitalStrikeRadius;
            float radSq = strikeRad * strikeRad;

            Vec2 bestPos = Vec2.Zero;
            int bestScore = 0;

            for (int i = 0; i < _sim.Entities.Count; i++)
            {
                var anchor = _sim.Entities[i];
                if (!anchor.Alive || anchor.IsResource || anchor.Faction == SquadFaction.Neutral) continue;
                if (!SquadBattleSim.AreEnemies(Faction, anchor.Faction)) continue;
                if (!_sim.IsVisibleTo(Faction, anchor)) continue;
                if (_sim.FogEnabled)
                {
                    int tx = _sim.Grid.TileX(anchor.Pos.X), tz = _sim.Grid.TileZ(anchor.Pos.Z);
                    bool fogOk = _sim.OrbitalStrikeRequiresVisible ? _sim.Fog.IsVisible(Faction, tx, tz) : _sim.Fog.IsExplored(Faction, tx, tz);
                    if (!fogOk) continue;
                }

                // Evita empilhar ataque orbital no mesmo ponto ja marcado.
                bool overlapsPending = false;
                for (int p = 0; p < _sim.PendingOrbitalStrikes.Count; p++)
                {
                    var pending = _sim.PendingOrbitalStrikes[p];
                    if (pending.Faction == Faction && Vec2.SqrDistance(pending.TargetPos, anchor.Pos) <= radSq)
                    { overlapsPending = true; break; }
                }
                if (overlapsPending) continue;

                int score = 0;
                for (int j = 0; j < _sim.Entities.Count; j++)
                {
                    var other = _sim.Entities[j];
                    if (!other.Alive || other.IsResource || other.Faction == SquadFaction.Neutral) continue;
                    if (!SquadBattleSim.AreEnemies(Faction, other.Faction)) continue;
                    if (!_sim.IsVisibleTo(Faction, other)) continue;
                    if (Vec2.SqrDistance(other.Pos, anchor.Pos) > radSq) continue;
                    if (other.IsHero) score += 3;
                    else if (other.IsBuilding) score += (other.Building != null && other.Building.IsMain) ? 3 : 2;
                    else if (other.IsUnitLike) score += other.IsWorker ? 1 : 1;
                }

                // Bonus para inimigos contestando um rele tatico.
                for (int r = 0; r < _sim.Relays.Count; r++)
                {
                    if (Vec2.Distance(anchor.Pos, _sim.Relays[r].Pos) <= _sim.Relays[r].CaptureRadius + 3f)
                    { score += 1; break; }
                }

                if (score > bestScore)
                {
                    bestScore = score;
                    bestPos = anchor.Pos;
                }
            }

            if (bestScore >= minScore && _sim.TryCallOrbitalStrike(Faction, bestPos))
            {
                float extraCd = Difficulty == SquadAiDifficulty.Easy ? 45f : Difficulty == SquadAiDifficulty.Hard ? 0f : 15f;
                _nextOrbitalAllowedTime = _sim.Time + _sim.GetOrbitalStrikeCooldownForFaction(Faction) + extraCd;
                Log("dispara ataque orbital (valor " + bestScore + ")");
            }
        }

        private int ArmySupply(List<SquadEntity> army)
        {
            int s = 0;
            foreach (var u in army) s += u.Unit != null ? u.Unit.Supply : 1;
            return s;
        }

        private void TryFocusFireHard(List<SquadEntity> attackers)
        {
            if (Difficulty != SquadAiDifficulty.Hard || attackers.Count == 0) return;

            for (int i = 0; i < attackers.Count; i++)
            {
                var u = attackers[i];
                if (_relayKeepIds.Contains(u.Id)) continue;
                if (!u.Alive || u.Unit == null || u.Order.Type == SquadOrderType.Cast) continue;
                if (u.Order.Type == SquadOrderType.Move || u.Order.Type == SquadOrderType.Attack) continue;
                float range = Math.Max(6f, u.Unit.AttackRange + 4f);
                float rSq = range * range;
                SquadEntity bestTarget = null;
                float bestScore = float.MinValue;
                for (int j = 0; j < _sim.Entities.Count; j++)
                {
                    var t = _sim.Entities[j];
                    if (!t.Alive || t.IsResource || t.Faction == SquadFaction.Neutral || !SquadBattleSim.AreEnemies(Faction, t.Faction)) continue;
                    if (!_sim.IsVisibleTo(Faction, t) || !_sim.CanHitDomain(u, t)) continue;
                    if (Vec2.SqrDistance(u.Pos, t.Pos) > rSq) continue;
                    float score = (1f - t.Hp01) * 40f
                        + (t.IsHero ? 15f : 0f)
                        + (t.Unit != null && t.Unit.Role == SquadUnitRole.Caster ? 12f : 0f)
                        + (t.Unit != null && t.Unit.Role == SquadUnitRole.Siege ? 8f : 0f);
                    if (score > bestScore) { bestScore = score; bestTarget = t; }
                }
                if (bestTarget != null && bestTarget.Hp01 < 0.70f && u.TargetId != bestTarget.Id)
                    _sim.IssueOrder(u, SquadOrder.Attack(bestTarget.Id));
            }
        }

        private void CommandArmy(SquadEntity main)
        {
            // Unidades de onda automatica (LanePush), trabalhadores e guardas em postura defensiva nao sao puxados pela IA
            var army = Mine(e => e.IsUnitLike && !e.IsWorker && !e.IsHero && !e.IsWaveUnit && !e.IsDefendingStance);
            var heroes = Mine(e => e.IsHero);
            int supply = ArmySupply(army);
            var enemyBase = FindEnemyBase();

            // 0) Respeita o tutorial inicial de Terra Nova ANTES de _defendUntil: apenas IA Arconde (Void) segura ondas e ataques nos Passos 1-3
            if (IsTutorialHoldActive())
            {
                _attacking = false;
                if (main != null)
                {
                    var mapCenter = new Vec2(_sim.Grid.WorldWidth * 0.5f, _sim.Grid.WorldHeight * 0.5f);
                    var rally = main.Pos + (mapCenter - main.Pos).Normalized * 14f;
                    var guardIds = new List<int>();
                    foreach (var u in army)
                    {
                        if (u.Order.Type == SquadOrderType.LanePush || (u.Order.Type == SquadOrderType.None && Vec2.Distance(u.Pos, rally) > 8f)
                            || (u.Order.Type == SquadOrderType.AttackMove && Vec2.Distance(u.Order.Point, rally) > 12f))
                            guardIds.Add(u.Id);
                    }
                    var tutRetreating = new List<SquadEntity>();
                    foreach (var h in heroes)
                    {
                        if (h.IsDefendingStance) continue;
                        if (h.Hp01 < HeroRetreatHpThreshold && Vec2.Distance(h.Pos, main.Pos) > 12f)
                        {
                            if (h.Order.Type != SquadOrderType.Move || Vec2.Distance(h.Order.Point, main.Pos) > 8f)
                            {
                                _sim.IssueOrder(h, SquadOrder.Move(main.Pos));
                                Log("campeão recua");
                            }
                            tutRetreating.Add(h);
                            continue;
                        }
                        if (h.Order.Type == SquadOrderType.LanePush || (h.Order.Type == SquadOrderType.None && Vec2.Distance(h.Pos, rally) > 8f)
                            || (h.Order.Type == SquadOrderType.AttackMove && Vec2.Distance(h.Order.Point, rally) > 12f))
                            guardIds.Add(h.Id);
                    }
                    if (tutRetreating.Count > 0) UseHeroAbilities(tutRetreating, main, isRetreating: true);
                    if (guardIds.Count > 0) _sim.IssueGroupOrder(guardIds, SquadOrder.Move(rally));
                }
                return;
            }

            // Separa campeoes em retirada dos aptos (sem zona morta entre 0.28f e 0.30f).
            var retreatingHeroes = new List<SquadEntity>();
            var activeHeroes = new List<SquadEntity>();
            foreach (var h in heroes)
            {
                if (h.IsDefendingStance) continue;
                if (h.Hp01 < HeroRetreatHpThreshold && main != null && Vec2.Distance(h.Pos, main.Pos) > 12f)
                {
                    if (h.Order.Type != SquadOrderType.Move || Vec2.Distance(h.Order.Point, main.Pos) > 8f)
                    {
                        _sim.IssueOrder(h, SquadOrder.Move(main.Pos));
                        Log("campeão recua");
                    }
                    retreatingHeroes.Add(h);
                    continue;
                }
                activeHeroes.Add(h);
            }

            // Permite cura, escudo, dispel e blink de fuga para campeoes em retirada.
            if (retreatingHeroes.Count > 0) UseHeroAbilities(retreatingHeroes, main, isRetreating: true);

            // Retira unidades nao-heroi muito feridas (Normal/Hard) quando longe da base principal.
            float unitRetreatHp = Difficulty == SquadAiDifficulty.Hard ? 0.28f : Difficulty == SquadAiDifficulty.Normal ? 0.22f : 0f;
            bool criticalBaseDefense = _sim.Time < _defendUntil && _defendPriority >= 3;
            var battleArmy = new List<SquadEntity>(army.Count);
            foreach (var u in army)
            {
                bool retreatEligible = unitRetreatHp > 0f && !criticalBaseDefense && main != null
                    && !u.IsSummoned && u.Unit != null && u.MaxHp >= 120
                    && u.Order.Type != SquadOrderType.Cast
                    && !HasAbilityKind(u.Unit, SquadAbilityKind.SuicideDetonate)
                    && (u.Unit.IsRanged || u.Unit.Role == SquadUnitRole.Caster || u.Unit.Role == SquadUnitRole.Siege || u.Unit.Role == SquadUnitRole.Elite || u.Unit.CostMetals >= 40);
                if (retreatEligible && u.Hp01 < unitRetreatHp && u.LastDamagedAt >= _sim.Time - 3f && Vec2.Distance(u.Pos, main.Pos) > 14f)
                {
                    if (u.Order.Type != SquadOrderType.Move || Vec2.Distance(u.Order.Point, main.Pos) > 8f)
                        _sim.IssueOrder(u, SquadOrder.Move(main.Pos));
                    continue;
                }
                if (retreatEligible && u.Hp01 < unitRetreatHp + 0.14f && Vec2.Distance(u.Pos, main.Pos) <= 14f)
                    continue;
                battleArmy.Add(u);
            }

            // 1) Defesa (durante cerco ativo, apenas ameaca critica prioridade >= 3 cancela o ataque).
            bool defensePreempts = _sim.Time < _defendUntil && (!_attacking || _defendPriority >= 3);
            if (defensePreempts)
            {
                foreach (var u in battleArmy)
                {
                    if (u.Order.Type == SquadOrderType.Cast || u.Order.Type == SquadOrderType.Attack) continue;
                    bool needsOrder = u.Order.Type == SquadOrderType.None
                        || u.Order.Type == SquadOrderType.Stop
                        || (u.Order.Type == SquadOrderType.AttackMove && Vec2.Distance(u.Order.Point, _defendPoint) > 12f);
                    if (needsOrder) _sim.IssueOrder(u, SquadOrder.AttackMove(_defendPoint));
                }
                foreach (var h in activeHeroes)
                {
                    if (!h.IsDefendingStance && h.Order.Type != SquadOrderType.Cast && h.Order.Type != SquadOrderType.Attack)
                    {
                        bool needsOrder = h.Order.Type == SquadOrderType.None
                            || h.Order.Type == SquadOrderType.Stop
                            || (h.Order.Type == SquadOrderType.AttackMove && Vec2.Distance(h.Order.Point, _defendPoint) > 12f);
                        if (needsOrder) _sim.IssueOrder(h, SquadOrder.AttackMove(_defendPoint));
                    }
                }
                if (activeHeroes.Count > 0) UseHeroAbilities(activeHeroes, main, isRetreating: false);
                TryFocusFireHard(battleArmy);
                _attacking = false;
                if (_defendPriority < 3) ContestRelays(battleArmy, main, enemyBase, supply, isBusy: true);
                return;
            }

            if (activeHeroes.Count > 0) UseHeroAbilities(activeHeroes, main, isRetreating: false);

            // 3) Ataque em ondas (na Conquista Planetária, respeita dificuldade: Fácil 190s, Normal 140s, Difícil 95s)
            float conquestFirstWave = Difficulty == SquadAiDifficulty.Easy ? 190f
                : Difficulty == SquadAiDifficulty.Hard ? 95f
                : 140f;
            float effectiveFirstWave = _sim.IsPlanetaryConquestMode ? Math.Min(FirstWaveSeconds, conquestFirstWave) : FirstWaveSeconds;
            bool thresholdMet = supply >= _attackThreshold;
            bool resourceStarvedPush = !thresholdMet && supply >= 6 && enemyBase != null && _sim.Time >= effectiveFirstWave
                && !HasQueuedCombatUnit() && !CanEverTrainCombatUnit(main);
            if (!_attacking && (thresholdMet || resourceStarvedPush) && enemyBase != null && _sim.Time >= effectiveFirstWave)
            {
                _attacking = true;
                WavesLaunched++;
                if (thresholdMet)
                    _attackThreshold = Math.Min(46, _attackThreshold + (Difficulty == SquadAiDifficulty.Hard ? 8 : 6));
                Log((resourceStarvedPush ? "lança onda final (sem recursos) " : "lança onda ") + WavesLaunched + " (" + supply + " sup)");
            }
            if (_attacking)
            {
                if (supply < 6 || enemyBase == null)
                {
                    _attacking = false;
                    Log("onda encerrada");
                }
                else
                {
                    ContestRelays(battleArmy, main, enemyBase, supply, isBusy: true);
                    var ids = new List<int>();
                    foreach (var u in battleArmy)
                    {
                        if (_relayKeepIds.Contains(u.Id)) continue;
                        if (u.Order.Type == SquadOrderType.None
                            || (u.Order.Type == SquadOrderType.AttackMove && Vec2.Distance(u.Order.Point, enemyBase.Pos) > 14f))
                            ids.Add(u.Id);
                    }
                    foreach (var h in activeHeroes)
                    {
                        if (h.Hp01 < 0.45f || h.IsDefendingStance) continue;
                        bool joinWave = h.Order.Type == SquadOrderType.None
                            || h.Order.Type == SquadOrderType.Stop
                            || h.Order.Type == SquadOrderType.Move
                            || (h.Order.Type == SquadOrderType.AttackMove && Vec2.Distance(h.Order.Point, enemyBase.Pos) > 14f);
                        if (joinWave)
                            ids.Add(h.Id);
                    }
                    if (ids.Count > 0) _sim.IssueGroupOrder(ids, SquadOrder.AttackMove(enemyBase.Pos));
                    TryFocusFireHard(battleArmy);
                    return;
                }
            }

            // 3.5) Contesta/captura Relés Táticos neutros ou inimigos
            ContestRelays(battleArmy, main, enemyBase, supply, isBusy: false);

            // 4) Caçar criaturas com o campeão + exército (XP estilo WC3)
            var camp = PickCreepCamp(activeHeroes, supply);
            if (camp != null)
            {
                var ids = new List<int>();
                foreach (var h in activeHeroes) if (!h.IsDefendingStance && h.Hp01 >= CreepHeroMinHp01 && h.Order.Type == SquadOrderType.None) ids.Add(h.Id);
                foreach (var u in battleArmy) if (u.Order.Type == SquadOrderType.None) ids.Add(u.Id);
                if (ids.Count > 0)
                {
                    _sim.IssueGroupOrder(ids, SquadOrder.AttackMove(camp.Center));
                    if (_creepCampTarget != camp.Id) Log("caça " + camp.NamePt);
                }
                _creepCampTarget = camp.Id;
                return;
            }

            // 5) Concentra no ponto de encontro em frente à base
            if (main != null)
            {
                var mapCenter = new Vec2(_sim.Grid.WorldWidth * 0.5f, _sim.Grid.WorldHeight * 0.5f);
                var rally = main.Pos + (mapCenter - main.Pos).Normalized * 14f;
                var idle = new List<int>();
                foreach (var u in battleArmy) if (u.Order.Type == SquadOrderType.None && Vec2.Distance(u.Pos, rally) > 8f) idle.Add(u.Id);
                foreach (var h in activeHeroes) if (!h.IsDefendingStance && h.Order.Type == SquadOrderType.None && Vec2.Distance(h.Pos, rally) > 8f) idle.Add(h.Id);
                if (idle.Count > 0) _sim.IssueGroupOrder(idle, SquadOrder.Move(rally));
            }
        }

        private void ContestRelays(List<SquadEntity> army, SquadEntity main, SquadEntity enemyBase, int supply, bool isBusy)
        {
            _relayKeepIds.Clear();
            if (_sim.Relays.Count == 0 || army.Count == 0)
            {
                _relayTargetId = 0;
                return;
            }

            int minNeutralSupply = Difficulty == SquadAiDifficulty.Easy ? 6 : 0;
            int minEnemySupply = Difficulty == SquadAiDifficulty.Easy ? 14 : Difficulty == SquadAiDifficulty.Hard ? 5 : 6;
            if (supply < minNeutralSupply)
            {
                _relayTargetId = 0;
                return;
            }

            SquadControlRelay best = null;
            float bestScore = float.MaxValue;
            for (int i = 0; i < _sim.Relays.Count; i++)
            {
                var r = _sim.Relays[i];
                if (r == null || r.Owner == Faction) continue;
                bool isEnemyOwned = r.Owner != SquadFaction.Neutral;
                if (isEnemyOwned && supply < minEnemySupply) continue;
                if (isEnemyOwned && Difficulty != SquadAiDifficulty.Hard && main != null && enemyBase != null && supply < 8
                    && Vec2.Distance(r.Pos, main.Pos) > Vec2.Distance(r.Pos, enemyBase.Pos))
                    continue;

                float dist = main != null ? Vec2.Distance(main.Pos, r.Pos) : Vec2.Distance(army[0].Pos, r.Pos);
                // Quando ocupado atacando/defendendo, captura apenas reles proximos de alguma unidade terrestre do exercito.
                if (isBusy)
                {
                    float minUnitDist = float.MaxValue;
                    for (int u = 0; u < army.Count; u++)
                    {
                        if (army[u].EffectiveAltitudeLayer != SquadAltitudeLayer.Ground) continue;
                        float ud = Vec2.Distance(army[u].Pos, r.Pos);
                        if (ud < minUnitDist) minUnitDist = ud;
                    }
                    if (minUnitDist > 26f) continue;
                    dist = minUnitDist;
                }

                // Prioriza relés neutros antes dos inimigos
                float score = dist + (isEnemyOwned ? 65f : 0f) + (r.Contested ? 20f : 0f);
                if (score < bestScore)
                {
                    bestScore = score;
                    best = r;
                }
            }
            if (best == null)
            {
                _relayTargetId = 0;
                return;
            }

            if (_relayTargetId != best.Id)
            {
                Log("contesta relé " + best.NamePt);
                _relayTargetId = best.Id;
            }

            float capRad = Math.Max(6f, best.CaptureRadius);
            int desired = isBusy ? 2
                : best.Owner == SquadFaction.Neutral ? 2
                : (Difficulty == SquadAiDifficulty.Hard ? 4 : Difficulty == SquadAiDifficulty.Easy ? 2 : 3);
            int assigned = 0;
            for (int i = 0; i < army.Count; i++)
            {
                var u = army[i];
                if (u.EffectiveAltitudeLayer != SquadAltitudeLayer.Ground) continue;
                bool onRelay = Vec2.Distance(u.Pos, best.Pos) <= capRad;
                bool headingToRelay = u.Order.Type == SquadOrderType.AttackMove && Vec2.Distance(u.Order.Point, best.Pos) <= capRad + 2f;
                if (onRelay || headingToRelay)
                {
                    assigned++;
                    if (assigned <= desired) _relayKeepIds.Add(u.Id);
                }
            }

            int need = desired - assigned;
            if (need <= 0) return;

            var squadIds = new List<int>(need);
            // Somente unidades terrestres (Ground) capturam relés em TickRelays
            for (int i = 0; i < army.Count && squadIds.Count < need; i++)
            {
                var u = army[i];
                if (_relayKeepIds.Contains(u.Id)) continue;
                if (u.EffectiveAltitudeLayer != SquadAltitudeLayer.Ground) continue;
                if (isBusy)
                {
                    bool nearRelay = Vec2.Distance(u.Pos, best.Pos) <= 26f;
                    bool eligibleBusy = nearRelay && (u.Order.Type == SquadOrderType.None || u.Order.Type == SquadOrderType.AttackMove);
                    if (!eligibleBusy) continue;
                }
                else if (u.Order.Type != SquadOrderType.None)
                {
                    continue;
                }
                squadIds.Add(u.Id);
                _relayKeepIds.Add(u.Id);
            }

            if (squadIds.Count > 0)
                _sim.IssueGroupOrder(squadIds, SquadOrder.AttackMove(best.Pos));
        }

        private SquadCreepCamp PickCreepCamp(List<SquadEntity> heroes, int armySupply)
        {
            SquadEntity lead = null;
            for (int i = 0; i < heroes.Count; i++)
            {
                if (heroes[i].Alive && heroes[i].Hp01 >= CreepHeroMinHp01 && (lead == null || heroes[i].Level > lead.Level))
                    lead = heroes[i];
            }
            if (lead == null) return null;
            int power = lead.Level * 2 + armySupply;
            var army = Mine(e => e.IsUnitLike && !e.IsWorker && !e.IsHero && !e.IsWaveUnit && !e.IsDefendingStance);
            SquadCreepCamp best = null; float bd = float.MaxValue;
            var home = FindMain();
            var enemyBase = FindEnemyBase();
            foreach (var c in _sim.Camps)
            {
                if (c.Cleared || c.Members.Count == 0) continue;
                // Só caça no próprio lado do mapa até o campeão líder chegar ao nível 4.
                if (lead.Level < 4 && home != null && enemyBase != null && Vec2.Distance(c.Center, home.Pos) > Vec2.Distance(c.Center, enemyBase.Pos)) continue;

                // Garante poder efetivo contra as camadas de todos os creeps vivos (impede mandar exército só-solo para acampamento aéreo)
                bool canClearAll = true;
                int aliveCreeps = 0;
                bool hasSpellResist = false;
                bool hasChaos = false;
                int minAntiLayerPower = int.MaxValue;
                bool hasNonGroundCreep = false;
                for (int m = 0; m < c.Members.Count; m++)
                {
                    var creep = _sim.GetAlive(c.Members[m]);
                    if (creep == null) continue;
                    aliveCreeps++;
                    if (creep.Unit != null && (creep.Unit.Level >= 6 || creep.Unit.SpellResistanceFactor < 0.99f)) hasSpellResist = true;
                    if (creep.Unit != null && (creep.Unit.Level >= 7 || creep.Unit.AttackType == SquadAttackType.Chaos)) hasChaos = true;

                    int antiLayerUnits = 0;
                    int antiLayerArmy = 0;
                    int antiLayerPower = 0;
                    for (int hi = 0; hi < heroes.Count; hi++)
                    {
                        if (heroes[hi].Alive && heroes[hi].Hp01 >= CreepHeroMinHp01 && _sim.CanHitDomain(heroes[hi], creep))
                        {
                            antiLayerUnits++;
                            antiLayerPower += Math.Max(2, heroes[hi].Level * 2);
                        }
                    }
                    for (int u = 0; u < army.Count; u++)
                    {
                        if (_sim.CanHitDomain(army[u], creep))
                        {
                            antiLayerUnits++;
                            antiLayerArmy++;
                            antiLayerPower += army[u].Unit != null ? Math.Max(1, army[u].Unit.Supply) : 1;
                        }
                    }
                    if (antiLayerUnits == 0) { canClearAll = false; break; }
                    if (creep.EffectiveAltitudeLayer != SquadAltitudeLayer.Ground)
                    {
                        hasNonGroundCreep = true;
                        if (army.Count >= 4 && antiLayerArmy < Math.Max(2, army.Count / 3))
                        { canClearAll = false; break; }
                        if (antiLayerPower < minAntiLayerPower) minAntiLayerPower = antiLayerPower;
                    }
                }
                if (!canClearAll || aliveCreeps == 0) continue;

                int need = c.Level * 3;
                if (hasSpellResist) need += 3; // Lv.6+ resistencia magica 30%
                if (hasChaos) need += 6;       // Lv.7+ dano Chaos (ignora armaduras)
                if (power < need) continue;
                if (hasNonGroundCreep && minAntiLayerPower < need) continue;

                float d = Vec2.Distance(lead.Pos, c.Center);
                if (d < bd) { bd = d; best = c; }
            }
            return best;
        }

        private SquadEntity FindBestAreaDamageTarget(SquadEntity hero, SquadAbilityDef a, int minHits)
        {
            float castRange = a.Range > 0f ? a.Range : 10f;
            float blastRad = Math.Max(1.5f, a.Radius);
            SquadEntity best = null;
            int bestCount = 0;

            for (int i = 0; i < _sim.Entities.Count; i++)
            {
                var anchor = _sim.Entities[i];
                if (!anchor.Alive || anchor.IsResource || !SquadBattleSim.AreEnemies(Faction, anchor.Faction)) continue;
                if (anchor.Faction == SquadFaction.Neutral && anchor.TargetId == 0 && hero.TargetId != anchor.Id && !anchor.Leashing && anchor.LastDamagedAt < _sim.Time - 5f)
                    continue;
                if (!_sim.IsVisibleTo(Faction, anchor) || !_sim.CanHitDomain(hero, anchor)) continue;
                if (_sim.DistanceEdge(hero, anchor) > castRange + 0.5f) continue;

                int hits = 0;
                for (int j = 0; j < _sim.Entities.Count; j++)
                {
                    var other = _sim.Entities[j];
                    if (!other.Alive || other.IsResource || other.IsMagicImmune || !SquadBattleSim.AreEnemies(Faction, other.Faction)) continue;
                    if (other.Faction == SquadFaction.Neutral && other.TargetId == 0 && hero.TargetId != other.Id && !other.Leashing && other.LastDamagedAt < _sim.Time - 5f)
                        continue;
                    if (!_sim.IsVisibleTo(Faction, other) || !_sim.CanHitDomain(hero, other)) continue;
                    if (Vec2.Distance(other.Pos, anchor.Pos) <= blastRad + other.Radius) hits++;
                }
                if (hits > bestCount)
                {
                    bestCount = hits;
                    best = anchor;
                }
            }
            return best != null && bestCount >= minHits ? best : null;
        }

        private static bool HasDispellableDebuff(SquadEntity e)
        {
            return e.StunTimer > 0f || e.SlowTimer > 0f || e.AttackSlowTimer > 0f
                || e.ArmorShredTimer > 0f || e.PoisonTimer > 0f || e.SilenceTimer > 0f
                || e.EnsnareTimer > 0f || e.GravityPulledTimer > 0f || e.TauntTimer > 0f;
        }

        private float ScoreEnemyTargetForHero(SquadEntity hero, SquadEntity e, float dist)
        {
            if (Difficulty == SquadAiDifficulty.Easy) return -dist;
            float score = -dist * 0.5f + (1f - e.Hp01) * (Difficulty == SquadAiDifficulty.Hard ? 35f : 15f);
            if (e.IsHero) score += Difficulty == SquadAiDifficulty.Hard ? 18f : 8f;
            if (e.Unit != null && e.Unit.Role == SquadUnitRole.Caster) score += 10f;
            return score;
        }

        private bool IsActiveEnemyForHero(SquadEntity hero, SquadEntity e)
        {
            if (!e.Alive || e.IsResource || !e.IsUnitLike || !SquadBattleSim.AreEnemies(Faction, e.Faction)) return false;
            // Ignora creeps neutros ociosos (so conjura em creeps efetivamente em combate)
            if (e.Faction == SquadFaction.Neutral && e.TargetId == 0 && hero.TargetId != e.Id && !e.Leashing && e.LastDamagedAt < _sim.Time - 5f)
                return false;
            return _sim.IsVisibleTo(Faction, e);
        }

        private SquadEntity FindBestEnemyInRange(SquadEntity hero, SquadAbilityDef a, float range, bool requireDomain, bool requireNotMagicImmune, Func<SquadEntity, bool> extraPred = null)
        {
            SquadEntity best = null;
            float bestScore = float.MinValue;
            for (int i = 0; i < _sim.Entities.Count; i++)
            {
                var e = _sim.Entities[i];
                if (!IsActiveEnemyForHero(hero, e)) continue;
                if (requireNotMagicImmune && e.IsMagicImmune) continue;
                if (requireDomain && !_sim.CanHitDomain(hero, e)) continue;
                float edgeDist = _sim.DistanceEdge(hero, e);
                if (edgeDist > range + 0.5f) continue;
                if (extraPred != null && !extraPred(e)) continue;
                float score = ScoreEnemyTargetForHero(hero, e, edgeDist);
                if (score > bestScore) { bestScore = score; best = e; }
            }
            return best;
        }

        private SquadEntity FindBestAllyInRange(SquadEntity hero, float range, Func<SquadEntity, bool> pred)
        {
            SquadEntity best = null;
            float bestHp = float.MaxValue;
            for (int i = 0; i < _sim.Entities.Count; i++)
            {
                var e = _sim.Entities[i];
                if (!e.Alive || e.IsResource || !e.IsUnitLike || e.Faction != Faction) continue;
                if (_sim.DistanceEdge(hero, e) > range + 0.5f) continue;
                if (pred != null && !pred(e)) continue;
                float prio = e.Hp01 - ((e.StunTimer > 0f || e.SilenceTimer > 0f) ? 0.35f : 0f);
                if (prio < bestHp) { bestHp = prio; best = e; }
            }
            return best;
        }

        private static float ResolveAbilityRange(SquadAbilityDef a)
        {
            if (a.Range > 0f) return a.Range;
            switch (a.Kind)
            {
                case SquadAbilityKind.GravityPull: return 14f;
                case SquadAbilityKind.Reveal: return 12f;
                case SquadAbilityKind.Heal:
                case SquadAbilityKind.Shield:
                case SquadAbilityKind.Dispel: return 9f;
                default: return 10f;
            }
        }

        private void UseHeroAbilities(List<SquadEntity> heroes, SquadEntity main, bool isRetreating)
        {
            var candidates = new List<HeroAbilityCandidate>(4);

            foreach (var h in heroes)
            {
                if (!h.Alive || h.Hero == null) continue;

                candidates.Clear();
                for (int s = 0; s < h.Hero.Abilities.Count; s++)
                {
                    if (_sim.CanCast(h, s) != SquadCommandResult.Ok) continue;
                    var a = h.Hero.Abilities[s];
                    if (a == null || !a.AutocastEnabled) continue;
                    if (a.Kind == SquadAbilityKind.SuicideDetonate) continue; // nunca autodestroi campeoes
                    if (isRetreating && a.Kind != SquadAbilityKind.Heal && a.Kind != SquadAbilityKind.Shield
                        && a.Kind != SquadAbilityKind.Dispel && a.Kind != SquadAbilityKind.BlinkStrike
                        && !(a.Kind == SquadAbilityKind.SiegeToggle && h.SiegeModeActive))
                        continue;

                    bool emergencyBypass = h.Hp01 < 0.35f || (isRetreating && (a.Kind == SquadAbilityKind.Heal || a.Kind == SquadAbilityKind.Shield || a.Kind == SquadAbilityKind.BlinkStrike || (a.Kind == SquadAbilityKind.SiegeToggle && h.SiegeModeActive)));
                    if (!emergencyBypass && a.AutocastManaReserve > 0f && h.Mana - a.ManaCost < a.AutocastManaReserve)
                        continue;

                    candidates.Add(new HeroAbilityCandidate { Slot = s, Priority = a.AutocastPriority });
                }
                if (candidates.Count == 0) continue;

                // Ordena por AutocastPriority desc; empate favorece slot mais alto (ex.: ultimate).
                candidates.Sort((x, y) =>
                {
                    int cmp = y.Priority.CompareTo(x.Priority);
                    return cmp != 0 ? cmp : y.Slot.CompareTo(x.Slot);
                });

                int enemiesNear = 0;
                SquadEntity cloakedTarget = null;
                float cd = float.MaxValue;
                bool heroHasDebuff = HasDispellableDebuff(h);

                for (int i = 0; i < _sim.Entities.Count; i++)
                {
                    var e = _sim.Entities[i];
                    if (!e.Alive || e.IsResource || !e.IsUnitLike || !SquadBattleSim.AreEnemies(Faction, e.Faction)) continue;
                    if (e.Faction == SquadFaction.Neutral && e.TargetId == 0 && h.TargetId != e.Id && !e.Leashing && e.LastDamagedAt < _sim.Time - 5f)
                        continue;
                    float d = Vec2.Distance(e.Pos, h.Pos);

                    // Deteccao honesta de furtividade: so considera camuflados em tile visivel que se expuseram recentemente.
                    bool isCloaker = e.Unit != null && (e.Unit.StartsCloaked || (e.Unit.Tags & SquadUnitTags.Cloaked) != 0 || (e.Tags & SquadUnitTags.Cloaked) != 0);
                    bool tileVisible = _sim.Grid == null || _sim.IsTileVisible(Faction, _sim.Grid.TileX(e.Pos.X), _sim.Grid.TileZ(e.Pos.Z));
                    if (isCloaker && tileVisible && d < 16f && e.RevealedTimer <= 0.1f && !_sim.IsDetectedBy(Faction, e)
                        && (e.CloakDelayTimer > 0f || e.LastDamagedAt >= _sim.Time - 2.5f))
                    {
                        if (d < cd) { cd = d; cloakedTarget = e; }
                    }

                    if (_sim.IsVisibleTo(Faction, e) && d < 9f) enemiesNear++;
                }

                for (int ci = 0; ci < candidates.Count; ci++)
                {
                    int s = candidates[ci].Slot;
                    var a = h.Hero.Abilities[s];
                    float abRange = ResolveAbilityRange(a);
                    float hpThreshold = a.AutocastHpThreshold > 0f ? a.AutocastHpThreshold : 0.65f;
                    bool casted = false;

                    switch (a.Kind)
                    {
                        case SquadAbilityKind.Heal:
                        {
                            float selfGate = isRetreating ? Math.Max(0.75f, hpThreshold) : hpThreshold;
                            if (h.Hp01 < selfGate)
                            {
                                casted = _sim.OrderCast(h, s, h.Id, h.Pos) == SquadCommandResult.Ok;
                                if (casted && isRetreating && main != null && Vec2.Distance(h.Pos, main.Pos) > 12f)
                                    _sim.IssueOrder(h, SquadOrder.Move(main.Pos), queue: true);
                            }
                            else if (!isRetreating)
                            {
                                var allyLow = FindBestAllyInRange(h, abRange, e => e.Hp01 < hpThreshold);
                                if (allyLow != null)
                                    casted = _sim.OrderCast(h, s, allyLow.Id, allyLow.Pos) == SquadCommandResult.Ok;
                            }
                            break;
                        }
                        case SquadAbilityKind.Shield:
                        {
                            float selfGate = isRetreating ? 1.0f : Math.Max(0.78f, hpThreshold);
                            if (h.ShieldHp < 10f && (isRetreating || enemiesNear >= 1 || h.Hp01 < selfGate))
                            {
                                casted = _sim.OrderCast(h, s, h.Id, h.Pos) == SquadCommandResult.Ok;
                                if (casted && isRetreating && main != null && Vec2.Distance(h.Pos, main.Pos) > 12f)
                                    _sim.IssueOrder(h, SquadOrder.Move(main.Pos), queue: true);
                            }
                            else if (!isRetreating)
                            {
                                var allyLow = FindBestAllyInRange(h, abRange, e => e.Hp01 < hpThreshold && e.ShieldHp < 10f);
                                if (allyLow != null)
                                    casted = _sim.OrderCast(h, s, allyLow.Id, allyLow.Pos) == SquadCommandResult.Ok;
                            }
                            break;
                        }
                        case SquadAbilityKind.Rally:
                            if (enemiesNear >= Math.Max(2, a.AutocastMinEnemies))
                                casted = _sim.OrderCast(h, s, 0, h.Pos) == SquadCommandResult.Ok;
                            break;
                        case SquadAbilityKind.Taunt:
                            if (enemiesNear >= Math.Max(2, a.AutocastMinEnemies) && h.Hp01 >= Math.Max(0.45f, hpThreshold - 0.15f))
                                casted = _sim.OrderCast(h, s, 0, h.Pos) == SquadCommandResult.Ok;
                            break;
                        case SquadAbilityKind.Stimpack:
                        {
                            var target = FindBestEnemyInRange(h, a, abRange, requireDomain: true, requireNotMagicImmune: false);
                            float minHp = Math.Max(0.55f, Math.Min(0.80f, hpThreshold));
                            if (target != null && h.Hp01 >= minHp && h.StimpackTimer <= 0.1f)
                                casted = _sim.OrderCast(h, s, 0, h.Pos) == SquadCommandResult.Ok;
                            break;
                        }
                        case SquadAbilityKind.SiegeToggle:
                        {
                            if (isRetreating && h.SiegeModeActive)
                            {
                                casted = _sim.OrderCast(h, s, 0, h.Pos) == SquadCommandResult.Ok;
                                if (casted && main != null && Vec2.Distance(h.Pos, main.Pos) > 12f)
                                    _sim.IssueOrder(h, SquadOrder.Move(main.Pos), queue: true);
                                break;
                            }
                            var target = FindBestEnemyInRange(h, a, abRange, requireDomain: true, requireNotMagicImmune: false);
                            float ed = target != null ? _sim.DistanceEdge(h, target) : float.MaxValue;
                            if (target != null && !h.SiegeModeActive && ed > 6f)
                                casted = _sim.OrderCast(h, s, 0, h.Pos) == SquadCommandResult.Ok;
                            else if (h.SiegeModeActive && (target == null || ed < 4f))
                                casted = _sim.OrderCast(h, s, 0, h.Pos) == SquadCommandResult.Ok;
                            break;
                        }
                        case SquadAbilityKind.Summon:
                        {
                            var target = FindBestEnemyInRange(h, a, abRange, requireDomain: false, requireNotMagicImmune: false);
                            if (target != null || enemiesNear >= 1)
                                casted = _sim.OrderCast(h, s, 0, target != null ? Vec2.Lerp(h.Pos, target.Pos, 0.4f) : h.Pos) == SquadCommandResult.Ok;
                            break;
                        }
                        case SquadAbilityKind.Reveal:
                            if (cloakedTarget != null && Vec2.Distance(h.Pos, cloakedTarget.Pos) <= abRange + 1.5f)
                                casted = _sim.OrderCast(h, s, 0, cloakedTarget.Pos) == SquadCommandResult.Ok;
                            break;
                        case SquadAbilityKind.Dispel:
                        {
                            if (heroHasDebuff)
                            {
                                casted = _sim.OrderCast(h, s, h.Id, h.Pos) == SquadCommandResult.Ok;
                                if (casted && isRetreating && main != null && Vec2.Distance(h.Pos, main.Pos) > 12f)
                                    _sim.IssueOrder(h, SquadOrder.Move(main.Pos), queue: true);
                                break;
                            }
                            var debuffedAlly = FindBestAllyInRange(h, abRange, HasDispellableDebuff);
                            if (debuffedAlly != null)
                            {
                                casted = _sim.OrderCast(h, s, debuffedAlly.Id, debuffedAlly.Pos) == SquadCommandResult.Ok;
                                break;
                            }
                            if (!isRetreating)
                            {
                                var buffedEnemy = FindBestEnemyInRange(h, a, abRange, requireDomain: true, requireNotMagicImmune: true,
                                    e => e.ShieldHp > 10f || e.RallyBuffTimer > 0.5f || e.StimpackTimer > 0.5f || e.IsSummoned);
                                if (buffedEnemy != null)
                                    casted = _sim.OrderCast(h, s, buffedEnemy.Id, buffedEnemy.Pos) == SquadCommandResult.Ok;
                            }
                            break;
                        }
                        case SquadAbilityKind.GravityPull:
                        {
                            var cosmicEnemy = FindBestEnemyInRange(h, a, abRange, requireDomain: false, requireNotMagicImmune: true,
                                e => e.EffectiveAltitudeLayer == SquadAltitudeLayer.Cosmic && e.GravityPulledTimer <= 0.1f);
                            if (cosmicEnemy != null)
                                casted = _sim.OrderCast(h, s, cosmicEnemy.Id, cosmicEnemy.Pos) == SquadCommandResult.Ok;
                            break;
                        }
                        case SquadAbilityKind.Ensnare:
                        {
                            var airEnemy = FindBestEnemyInRange(h, a, abRange, requireDomain: true, requireNotMagicImmune: true,
                                e => e.EffectiveAltitudeLayer == SquadAltitudeLayer.Air && e.EnsnareTimer <= 0.2f);
                            var target = airEnemy ?? FindBestEnemyInRange(h, a, abRange, requireDomain: true, requireNotMagicImmune: true,
                                e => e.EffectiveAltitudeLayer == SquadAltitudeLayer.Ground && e.EnsnareTimer <= 0.2f);
                            if (target != null)
                                casted = _sim.OrderCast(h, s, target.Id, target.Pos) == SquadCommandResult.Ok;
                            break;
                        }
                        case SquadAbilityKind.ManaBurn:
                        {
                            var manaEnemy = FindBestEnemyInRange(h, a, abRange, requireDomain: true, requireNotMagicImmune: true, e => e.Mana >= 30f);
                            if (manaEnemy != null)
                                casted = _sim.OrderCast(h, s, manaEnemy.Id, manaEnemy.Pos) == SquadCommandResult.Ok;
                            break;
                        }
                        case SquadAbilityKind.Silence:
                        {
                            var target = FindBestEnemyInRange(h, a, abRange, requireDomain: true, requireNotMagicImmune: true,
                                    e => e.SilenceTimer <= 0.2f && e.Mana >= 30f)
                                ?? FindBestEnemyInRange(h, a, abRange, requireDomain: true, requireNotMagicImmune: true,
                                    e => e.SilenceTimer <= 0.2f && e.Unit != null && e.Unit.Role == SquadUnitRole.Caster);
                            if (target != null)
                                casted = _sim.OrderCast(h, s, target.Id, target.Pos) == SquadCommandResult.Ok;
                            break;
                        }
                        case SquadAbilityKind.SuicideDetonate:
                            break;
                        case SquadAbilityKind.BlinkStrike:
                        {
                            if (h.EnsnareTimer > 0f) break;
                            if (isRetreating)
                            {
                                if (main != null && Vec2.Distance(h.Pos, main.Pos) > 5f)
                                {
                                    Vec2 dir = (main.Pos - h.Pos).Normalized;
                                    float hop = Math.Min(Vec2.Distance(h.Pos, main.Pos), a.Range > 0f ? Math.Max(1.5f, a.Range) : 8f);
                                    Vec2 escapePos = h.Pos + dir * hop;
                                    if (h.IsEffectivelyFlying || _sim.Grid.TryNearestWalkable(escapePos, out escapePos, 8))
                                        casted = _sim.OrderCast(h, s, 0, escapePos) == SquadCommandResult.Ok;
                                    if (casted && Vec2.Distance(h.Pos, main.Pos) > 12f)
                                        _sim.IssueOrder(h, SquadOrder.Move(main.Pos), queue: true);
                                }
                            }
                            else if (h.Hp01 >= 0.45f)
                            {
                                var target = FindBestEnemyInRange(h, a, abRange, requireDomain: true, requireNotMagicImmune: true,
                                    e => _sim.DistanceEdge(h, e) >= 3.5f);
                                if (target != null)
                                    casted = _sim.OrderCast(h, s, target.Id, target.Pos) == SquadCommandResult.Ok;
                            }
                            break;
                        }
                        case SquadAbilityKind.AreaDamage:
                        {
                            var aoeTarget = FindBestAreaDamageTarget(h, a, Math.Max(2, a.AutocastMinEnemies));
                            if (aoeTarget != null)
                                casted = _sim.OrderCast(h, s, aoeTarget.Id, aoeTarget.Pos) == SquadCommandResult.Ok;
                            break;
                        }
                        case SquadAbilityKind.ArmorShred:
                        {
                            var target = FindBestEnemyInRange(h, a, abRange, requireDomain: true, requireNotMagicImmune: true, e => e.ArmorShredTimer <= 0.2f);
                            if (target != null)
                                casted = _sim.OrderCast(h, s, target.Id, target.Pos) == SquadCommandResult.Ok;
                            break;
                        }
                        case SquadAbilityKind.PoisonDoT:
                        {
                            var target = FindBestEnemyInRange(h, a, abRange, requireDomain: true, requireNotMagicImmune: true, e => e.PoisonTimer <= 0.2f);
                            if (target != null)
                                casted = _sim.OrderCast(h, s, target.Id, target.Pos) == SquadCommandResult.Ok;
                            break;
                        }
                        case SquadAbilityKind.Slow:
                        {
                            var target = FindBestEnemyInRange(h, a, abRange, requireDomain: true, requireNotMagicImmune: true, e => e.SlowTimer <= 0.2f);
                            if (target != null)
                                casted = _sim.OrderCast(h, s, target.Id, target.Pos) == SquadCommandResult.Ok;
                            break;
                        }
                        case SquadAbilityKind.Stun:
                        {
                            var target = FindBestEnemyInRange(h, a, abRange, requireDomain: true, requireNotMagicImmune: true, e => e.StunTimer <= 0.1f);
                            if (target != null)
                                casted = _sim.OrderCast(h, s, target.Id, target.Pos) == SquadCommandResult.Ok;
                            break;
                        }
                        case SquadAbilityKind.Damage:
                        default:
                        {
                            var target = FindBestEnemyInRange(h, a, abRange, requireDomain: true, requireNotMagicImmune: true);
                            if (target != null)
                                casted = _sim.OrderCast(h, s, target.Id, target.Pos) == SquadCommandResult.Ok;
                            break;
                        }
                    }

                    if (casted) break;
                }
            }
        }

        private SquadEntity FindEnemyBase()
        {
            var enemy = Faction == SquadFaction.Void ? SquadFaction.Expedition : SquadFaction.Void;
            SquadEntity best = null;
            foreach (var e in _sim.Entities)
            {
                if (e.Faction != enemy || !e.IsBuilding || !e.Alive) continue;
                if (e.IsPrimaryCitadel) return e;
                if (best == null || (e.Building != null && e.Building.IsMain && (best.Building == null || !best.Building.IsMain))) best = e;
            }
            return best;
        }
    }

    public sealed partial class SquadBattleSim
    {
        /// <summary>Treina sem gerar alerta (usado pela IA para não poluir o feed do jogador).</summary>
        public bool TryTrainSilently(SquadEntity building, string unitId)
        {
            if (CanTrain(building, unitId) != SquadCommandResult.Ok) return false;
            return TryTrain(building, unitId) == SquadCommandResult.Ok;
        }
    }
}
