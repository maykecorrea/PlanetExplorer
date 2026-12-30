using System;
using System.Collections.Generic;

namespace PlanetDiscover.Core.SquadBattle
{
    /// <summary>
    /// Seleção RTS (regras puras): caixa de seleção que prioriza unidades próprias, clique simples, Shift para somar,
    /// duplo clique para todos do mesmo tipo, grupos de controle 0-9 (Ctrl+N grava, Shift+N soma, N chama).
    /// </summary>
    public sealed class SquadSelection
    {
        public const int MaxSelection = 24;
        public readonly List<int> Selected = new List<int>();
        private readonly List<int>[] _groups = new List<int>[10];
        public readonly SquadFaction Owner;
        public int Version { get; private set; }

        public SquadSelection(SquadFaction owner)
        {
            Owner = owner;
            for (int i = 0; i < 10; i++) _groups[i] = new List<int>();
        }

        public IReadOnlyList<int> Group(int index) => _groups[Clamp(index)];
        private static int Clamp(int i) => Math.Max(0, Math.Min(9, i));
        private void Changed() => Version++;

        public void Clear() { if (Selected.Count > 0) { Selected.Clear(); Changed(); } }

        public void SetSingle(int id) { Selected.Clear(); if (id != 0) Selected.Add(id); Changed(); }

        public void Toggle(SquadBattleSim sim, int id)
        {
            var e = sim.GetAlive(id);
            if (e == null) return;
            if (Selected.Contains(id)) { Selected.Remove(id); Changed(); return; }
            // Só soma unidades próprias numa seleção de unidades próprias
            if (e.Faction != Owner || Selected.Count >= MaxSelection) { SetSingle(id); return; }
            if (Selected.Count > 0) { var first = sim.GetAlive(Selected[0]); if (first != null && first.Faction != Owner) Selected.Clear(); }
            Selected.Add(id); Changed();
        }

        /// <summary>Aplica uma caixa de seleção: prioriza unidades próprias; depois construções próprias; senão um único alvo.</summary>
        public void ApplyBox(SquadBattleSim sim, IList<int> candidates, bool additive)
        {
            var ownUnits = new List<SquadEntity>();
            var ownBuildings = new List<SquadEntity>();
            SquadEntity other = null;
            foreach (var id in candidates)
            {
                var e = sim.GetAlive(id);
                if (e == null || e.IsResource) continue;
                if (e.Faction == Owner) { if (e.IsUnitLike) ownUnits.Add(e); else if (e.IsBuilding) ownBuildings.Add(e); }
                else if (other == null && sim.IsVisibleTo(Owner, e)) other = e;
            }
            var pick = ownUnits.Count > 0 ? ownUnits : ownBuildings.Count > 0 ? ownBuildings : null;
            if (!additive) Selected.Clear();
            else if (Selected.Count > 0 && pick != null) { var first = sim.GetAlive(Selected[0]); if (first == null || first.Faction != Owner) Selected.Clear(); }
            if (pick != null)
            {
                // Campeões primeiro (como no WC3), depois por papel
                pick.Sort((a, b) => SortKey(a).CompareTo(SortKey(b)));
                foreach (var e in pick) { if (Selected.Count >= MaxSelection) break; if (!Selected.Contains(e.Id)) Selected.Add(e.Id); }
            }
            else if (other != null && !additive) Selected.Add(other.Id);
            Changed();
        }

        public static int SortKey(SquadEntity e)
        {
            if (e.IsHero) return 0;
            if (e.IsBuilding) return 1000;
            if (e.Unit == null) return 900;
            int roleBase;
            switch (e.Unit.Role)
            {
                case SquadUnitRole.Elite: roleBase = 10; break;
                case SquadUnitRole.Melee: roleBase = 20; break;
                case SquadUnitRole.Ranged: roleBase = 30; break;
                case SquadUnitRole.Caster: roleBase = 40; break;
                case SquadUnitRole.Siege: roleBase = 50; break;
                case SquadUnitRole.Worker: roleBase = 80; break;
                default: roleBase = 60; break;
            }
            var layer = e.EffectiveAltitudeLayer;
            int altRank = layer == SquadAltitudeLayer.Cosmic ? 0 : (layer == SquadAltitudeLayer.Air ? 1 : 2);
            bool isDetector = e.Unit.IsDetector || (e.Tags & SquadUnitTags.Detector) != 0;
            bool isCloaked = e.IsCurrentlyCloaked;
            return roleBase * 10 + altRank * 4 + (isDetector ? 0 : 2) + (isCloaked ? 0 : 1);
        }

        public static string SubgroupKeyOf(SquadEntity e)
        {
            if (e == null) return "";
            if (e.IsHero) return "hero";
            if (e.IsBuilding) return "b:" + e.DefId;
            bool isDetector = e.Unit != null && (e.Unit.IsDetector || (e.Tags & SquadUnitTags.Detector) != 0);
            bool isCloaked = e.IsCurrentlyCloaked;
            return e.DefId + "|" + e.EffectiveAltitudeLayer + (isDetector ? "|D" : "") + (isCloaked ? "|C" : "");
        }

        /// <summary>Duplo clique / Ctrl+clique: todos os visíveis (na tela) do mesmo tipo.</summary>
        public void SelectSameType(SquadBattleSim sim, int id, IList<int> onScreen, bool additive)
        {
            var e = sim.GetAlive(id);
            if (e == null) return;
            if (e.Faction != Owner) { SetSingle(id); return; }
            if (!additive) Selected.Clear();
            foreach (var cid in onScreen)
            {
                var c = sim.GetAlive(cid);
                if (c == null || c.Faction != Owner || c.DefId != e.DefId) continue;
                if (Selected.Count >= MaxSelection) break;
                if (!Selected.Contains(cid)) Selected.Add(cid);
            }
            if (!Selected.Contains(id) && Selected.Count < MaxSelection) Selected.Insert(0, id);
            Changed();
        }

        public void AssignGroup(int index, SquadBattleSim sim = null) { var g = _groups[Clamp(index)]; g.Clear(); g.AddRange(OwnedOnly(Selected, sim)); Changed(); }
        public void AddToGroup(int index, SquadBattleSim sim = null) { var g = _groups[Clamp(index)]; foreach (var id in OwnedOnly(Selected, sim)) if (!g.Contains(id)) g.Add(id); Changed(); }

        private readonly List<int> _ownedScratch = new List<int>();
        private List<int> OwnedOnly(List<int> ids, SquadBattleSim sim)
        {
            _ownedScratch.Clear();
            foreach (var id in ids)
            {
                if (sim != null)
                {
                    var e = sim.Get(id);
                    if (e == null || e.Faction != Owner) continue;
                }
                _ownedScratch.Add(id);
            }
            return _ownedScratch;
        }

        public bool RecallGroup(SquadBattleSim sim, int index)
        {
            var g = _groups[Clamp(index)];
            g.RemoveAll(id =>
            {
                var e = sim.Get(id);
                return e == null || e.Faction != Owner || (!e.Alive && !e.IsHero);
            });
            if (g.Count == 0) return false;
            Selected.Clear();
            foreach (var id in g) { var e = sim.Get(id); if (e != null && e.Alive && e.Faction == Owner) Selected.Add(id); }
            Changed();
            return Selected.Count > 0;
        }

        /// <summary>Remove mortos/esgotados (campeões mortos saem da seleção mas permanecem nos grupos para quando reviverem).</summary>
        public void Prune(SquadBattleSim sim)
        {
            int before = Selected.Count;
            Selected.RemoveAll(id => sim.GetAlive(id) == null);
            if (Selected.Count > 0)
            {
                var first = sim.GetAlive(Selected[0]);
                if (first != null && first.Faction != Owner && !sim.IsVisibleTo(Owner, first)) Selected.Clear();
            }
            for (int i = 0; i < 10; i++) _groups[i].RemoveAll(id => { var e = sim.Get(id); return e == null || e.Faction != Owner || (!e.Alive && !e.IsHero); });
            if (before != Selected.Count) Changed();
        }

        public bool HasOwnedSelection(SquadBattleSim sim)
        {
            foreach (var id in Selected) { var e = sim.GetAlive(id); if (e != null && e.Faction == Owner) return true; }
            return false;
        }

        /// <summary>Entidade ativa do cartão de comando (Tab alterna subgrupos considerando altitude, detector e camuflagem).</summary>
        public SquadEntity Primary(SquadBattleSim sim, int subgroupIndex = 0)
        {
            var keys = SubgroupKeys(sim);
            if (keys.Count == 0) return null;
            string key = keys[((subgroupIndex % keys.Count) + keys.Count) % keys.Count];
            foreach (var id in Selected)
            {
                var e = sim.GetAlive(id);
                if (e != null && (SubgroupKeyOf(e) == key || e.RoleKey == key)) return e;
            }
            return null;
        }

        public List<string> SubgroupKeys(SquadBattleSim sim)
        {
            var list = new List<string>();
            var ents = new List<SquadEntity>();
            foreach (var id in Selected) { var e = sim.GetAlive(id); if (e != null) ents.Add(e); }
            ents.Sort((a, b) => SortKey(a).CompareTo(SortKey(b)));
            foreach (var e in ents)
            {
                string key = SubgroupKeyOf(e);
                if (!list.Contains(key)) list.Add(key);
            }
            return list;
        }

        public List<int> IdsWithRole(SquadBattleSim sim, string roleKey)
        {
            var list = new List<int>();
            foreach (var id in Selected)
            {
                var e = sim.GetAlive(id);
                if (e != null && e.Faction == Owner && (SubgroupKeyOf(e) == roleKey || e.RoleKey == roleKey)) list.Add(id);
            }
            return list;
        }
    }

    /// <summary>Clique direito inteligente (smart command) igual ao WC3/SC, respeitando camadas Ground/Air/Cosmic.</summary>
    public static class SquadSmartCommand
    {
        public static SquadOrderType Issue(SquadBattleSim sim, IList<int> selected, SquadFaction owner, Vec2 point, int clickedId, bool queue)
        {
            var clicked = sim.GetAlive(clickedId);
            if (clicked != null && !clicked.IsResource && clicked.Faction != owner && !sim.IsVisibleTo(owner, clicked)) clicked = null;
            var own = new List<int>();
            foreach (var id in selected) { var e = sim.GetAlive(id); if (e != null && e.Faction == owner) own.Add(id); }
            if (own.Count == 0) return SquadOrderType.None;

            SquadOrderType result = SquadOrderType.Move;
            var movers = new List<int>();
            foreach (var id in own)
            {
                var e = sim.Get(id);
                if (e.IsBuilding)
                {
                    sim.SetRally(e, clicked != null ? clicked.Pos : point, clicked?.Id ?? 0);
                    continue;
                }
                if (clicked != null && clicked.IsResource && e.IsWorker) { sim.IssueOrder(e, SquadOrder.Gather(clicked.Id), queue); result = SquadOrderType.Gather; continue; }
                if (clicked != null && clicked.IsBuilding && clicked.Faction == owner && e.IsWorker && e.Carry > 0 && clicked.Building.IsDropoff) { sim.IssueOrder(e, SquadOrder.Return(), queue); result = SquadOrderType.ReturnCargo; continue; }
                if (clicked != null && clicked.IsBuilding && clicked.Faction == owner && e.IsWorker && (!clicked.Building.IsDropoff || e.Carry == 0) && clicked.Building != null && (clicked.UnderConstruction || clicked.Hp < clicked.MaxHp - 0.01f)) { sim.IssueOrder(e, SquadOrder.Repair(clicked.Id), queue); result = SquadOrderType.Repair; continue; }
                if (clicked != null && !clicked.IsResource && SquadBattleSim.AreEnemies(owner, clicked.Faction))
                {
                    if (sim.CanHitDomain(e, clicked))
                    {
                        sim.IssueOrder(e, SquadOrder.Attack(clicked.Id), queue);
                        result = SquadOrderType.Attack;
                        continue;
                    }
                    // Nao emite Attack contra alvo em camada inacessivel (ex.: Cosmic para tropa terrestre)
                    movers.Add(id);
                    continue;
                }
                movers.Add(id);
            }
            if (movers.Count > 0)
            {
                Vec2 moveTarget = (clicked != null && !clicked.IsResource && SquadBattleSim.AreEnemies(owner, clicked.Faction))
                    ? clicked.Pos
                    : point;
                sim.IssueGroupOrder(movers, SquadOrder.Move(moveTarget), queue);
            }
            return result;
        }
    }
}
