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
        private readonly List<int> _ownedScratch = new List<int>();
        private readonly List<int> _prevScratch = new List<int>();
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

        private void SnapshotSelected()
        {
            _prevScratch.Clear();
            _prevScratch.AddRange(Selected);
        }

        private bool SelectedDiffersFromSnapshot()
        {
            if (_prevScratch.Count != Selected.Count) return true;
            for (int i = 0; i < Selected.Count; i++)
            {
                if (_prevScratch[i] != Selected[i]) return true;
            }
            return false;
        }

        private void SortSelected(SquadBattleSim sim)
        {
            if (Selected.Count <= 1) return;
            Selected.Sort((a, b) => CompareEntities(sim.GetAlive(a), sim.GetAlive(b)));
        }

        private static int CompareEntities(SquadEntity a, SquadEntity b)
        {
            if (ReferenceEquals(a, b)) return 0;
            if (a == null) return 1;
            if (b == null) return -1;
            int cmp = SortKey(a).CompareTo(SortKey(b));
            if (cmp != 0) return cmp;
            cmp = string.CompareOrdinal(a.DefId ?? "", b.DefId ?? "");
            if (cmp != 0) return cmp;
            return a.Id.CompareTo(b.Id);
        }

        private bool IsValidGroupMember(SquadBattleSim sim, int id)
        {
            if (id == 0) return false;
            if (sim == null) return true;
            var e = sim.Get(id);
            return e != null && e.Faction == Owner && !e.IsResource && (e.Alive || e.IsHero);
        }

        private void RemoveInvalidFromSelected(SquadBattleSim sim)
        {
            Selected.RemoveAll(id =>
            {
                var e = sim.GetAlive(id);
                return e == null || e.Faction != Owner || e.IsResource;
            });
        }

        private void GetOwnedSelectionKinds(SquadBattleSim sim, out bool hasUnits, out bool hasBuildings)
        {
            hasUnits = false;
            hasBuildings = false;
            for (int i = 0; i < Selected.Count; i++)
            {
                var e = sim.GetAlive(Selected[i]);
                if (e == null || e.Faction != Owner || e.IsResource) continue;
                if (e.IsUnitLike) hasUnits = true;
                else if (e.IsBuilding) hasBuildings = true;
                if (hasUnits && hasBuildings) return;
            }
        }

        public void Clear() { if (Selected.Count > 0) { Selected.Clear(); Changed(); } }

        public void SetSingle(int id)
        {
            if (id == 0)
            {
                Clear();
                return;
            }
            if (Selected.Count == 1 && Selected[0] == id) return;
            Selected.Clear();
            Selected.Add(id);
            Changed();
        }

        public void Toggle(SquadBattleSim sim, int id)
        {
            if (sim == null) return;
            if (Selected.Contains(id)) { Selected.Remove(id); Changed(); return; }
            var e = sim.GetAlive(id);
            if (e == null || !sim.IsVisibleTo(Owner, e)) return;
            if (e.Faction != Owner || e.IsResource)
            {
                if (!HasOwnedSelection(sim)) SetSingle(id);
                return;
            }
            if (!e.IsUnitLike && !e.IsBuilding) return;

            SnapshotSelected();
            RemoveInvalidFromSelected(sim);
            GetOwnedSelectionKinds(sim, out bool hasOwnUnits, out bool hasOwnBuildings);
            if (e.IsUnitLike)
            {
                if (hasOwnBuildings) Selected.RemoveAll(sid => { var se = sim.GetAlive(sid); return se != null && se.IsBuilding; });
            }
            else if (hasOwnUnits)
            {
                // Nao mistura construcoes numa selecao de unidades proprias (prioridade igual a ApplyBox).
                Selected.Clear();
                Selected.AddRange(_prevScratch);
                return;
            }

            if (Selected.Count >= MaxSelection)
            {
                Selected.Clear();
                Selected.AddRange(_prevScratch);
                return;
            }
            if (!Selected.Contains(id)) Selected.Add(id);
            SortSelected(sim);
            if (SelectedDiffersFromSnapshot()) Changed();
        }

        /// <summary>Aplica uma caixa de seleção: prioriza unidades próprias; depois construções próprias; senão um único alvo.</summary>
        public void ApplyBox(SquadBattleSim sim, IList<int> candidates, bool additive)
        {
            if (sim == null) return;
            SnapshotSelected();

            var ownUnits = new List<SquadEntity>();
            var ownBuildings = new List<SquadEntity>();
            SquadEntity other = null;
            if (candidates != null)
            {
                foreach (var id in candidates)
                {
                    var e = sim.GetAlive(id);
                    if (e == null || e.IsResource) continue;
                    if (e.Faction == Owner)
                    {
                        if (e.IsUnitLike) ownUnits.Add(e);
                        else if (e.IsBuilding) ownBuildings.Add(e);
                    }
                    else if (other == null && sim.IsVisibleTo(Owner, e)) other = e;
                }
            }

            var pick = ownUnits.Count > 0 ? ownUnits : ownBuildings.Count > 0 ? ownBuildings : null;
            if (!additive)
            {
                Selected.Clear();
            }
            else if (pick != null)
            {
                RemoveInvalidFromSelected(sim);
                GetOwnedSelectionKinds(sim, out bool hasOwnUnits, out bool hasOwnBuildings);
                if (ownUnits.Count > 0)
                {
                    if (hasOwnBuildings) Selected.RemoveAll(sid => { var se = sim.GetAlive(sid); return se != null && se.IsBuilding; });
                }
                else if (hasOwnUnits)
                {
                    pick = null;
                }
            }

            if (pick != null)
            {
                // Campeões primeiro (como no WC3), depois por papel
                pick.Sort(CompareEntities);
                foreach (var e in pick)
                {
                    if (Selected.Count >= MaxSelection) break;
                    if (!Selected.Contains(e.Id)) Selected.Add(e.Id);
                }
                SortSelected(sim);
            }
            else if (other != null && !additive)
            {
                Selected.Add(other.Id);
            }

            if (SelectedDiffersFromSnapshot()) Changed();
        }

        public static int SortKey(SquadEntity e)
        {
            if (e == null) return int.MaxValue;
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
            if (e.IsHero) return "hero:" + (e.DefId ?? "");
            if (e.IsBuilding) return "b:" + (e.DefId ?? "");
            bool isDetector = e.Unit != null && (e.Unit.IsDetector || (e.Tags & SquadUnitTags.Detector) != 0);
            return (e.DefId ?? "") + "|" + e.EffectiveAltitudeLayer + (isDetector ? "|D" : "");
        }

        /// <summary>Duplo clique / Ctrl+clique: todos os visíveis (na tela) do mesmo tipo.</summary>
        public void SelectSameType(SquadBattleSim sim, int id, IList<int> onScreen, bool additive)
        {
            if (sim == null) return;
            var e = sim.GetAlive(id);
            if (e == null || !sim.IsVisibleTo(Owner, e)) return;
            if (e.Faction != Owner || e.IsResource)
            {
                if (!additive || !HasOwnedSelection(sim)) SetSingle(id);
                return;
            }
            if (!e.IsUnitLike && !e.IsBuilding) return;

            SnapshotSelected();
            if (!additive)
            {
                Selected.Clear();
            }
            else
            {
                RemoveInvalidFromSelected(sim);
                GetOwnedSelectionKinds(sim, out bool hasOwnUnits, out bool hasOwnBuildings);
                if (e.IsUnitLike)
                {
                    if (hasOwnBuildings) Selected.RemoveAll(sid => { var se = sim.GetAlive(sid); return se != null && se.IsBuilding; });
                }
                else if (hasOwnUnits)
                {
                    Selected.Clear();
                    Selected.AddRange(_prevScratch);
                    return;
                }
            }

            if (!Selected.Contains(id) && Selected.Count < MaxSelection) Selected.Add(id);

            if (onScreen != null && Selected.Count < MaxSelection)
            {
                var matches = new List<SquadEntity>();
                for (int i = 0; i < onScreen.Count; i++)
                {
                    int cid = onScreen[i];
                    if (cid == id || Selected.Contains(cid)) continue;
                    var c = sim.GetAlive(cid);
                    if (c == null || c.Faction != Owner || c.IsResource || c.Kind != e.Kind || c.DefId != e.DefId) continue;
                    if (!matches.Contains(c)) matches.Add(c);
                }
                matches.Sort(CompareEntities);
                for (int i = 0; i < matches.Count && Selected.Count < MaxSelection; i++)
                {
                    int cid = matches[i].Id;
                    if (!Selected.Contains(cid)) Selected.Add(cid);
                }
            }

            SortSelected(sim);
            if (SelectedDiffersFromSnapshot()) Changed();
        }

        /// <summary>Grava o grupo de controle (passe <paramref name="sim"/> para filtrar posse/estado e evitar IDs inimigos ou mortos).</summary>
        public void AssignGroup(int index, SquadBattleSim sim = null)
        {
            var g = _groups[Clamp(index)];
            g.Clear();
            // Quando sim == null (chamadores legados sem contexto), OwnedOnly so pode descartar id == 0; RecallGroup/Prune sempre filtram posse com sim.
            var owned = OwnedOnly(Selected, sim);
            for (int i = 0; i < owned.Count && g.Count < MaxSelection; i++)
            {
                int id = owned[i];
                if (!g.Contains(id)) g.Add(id);
            }
            Changed();
        }

        /// <summary>Adiciona a selecao atual ao grupo de controle, respeitando o limite <see cref="MaxSelection"/>.</summary>
        public void AddToGroup(int index, SquadBattleSim sim = null)
        {
            var g = _groups[Clamp(index)];
            bool modified = false;
            if (sim != null)
            {
                int removed = g.RemoveAll(id => !IsValidGroupMember(sim, id));
                if (removed > 0) modified = true;
            }
            if (g.Count > MaxSelection)
            {
                g.RemoveRange(MaxSelection, g.Count - MaxSelection);
                modified = true;
            }
            var owned = OwnedOnly(Selected, sim);
            for (int i = 0; i < owned.Count && g.Count < MaxSelection; i++)
            {
                int id = owned[i];
                if (!g.Contains(id)) { g.Add(id); modified = true; }
            }
            if (modified) Changed();
        }

        private List<int> OwnedOnly(List<int> ids, SquadBattleSim sim)
        {
            _ownedScratch.Clear();
            for (int i = 0; i < ids.Count; i++)
            {
                int id = ids[i];
                if (!IsValidGroupMember(sim, id)) continue;
                _ownedScratch.Add(id);
            }
            return _ownedScratch;
        }

        public bool RecallGroup(SquadBattleSim sim, int index)
        {
            if (sim == null) return false;
            var g = _groups[Clamp(index)];
            g.RemoveAll(id => !IsValidGroupMember(sim, id));
            if (g.Count > MaxSelection) g.RemoveRange(MaxSelection, g.Count - MaxSelection);
            if (g.Count == 0) return false;

            SnapshotSelected();
            Selected.Clear();
            for (int i = 0; i < g.Count && Selected.Count < MaxSelection; i++)
            {
                int id = g[i];
                var e = sim.GetAlive(id);
                if (e != null && e.Faction == Owner && !e.IsResource && !Selected.Contains(id)) Selected.Add(id);
            }
            SortSelected(sim);
            if (SelectedDiffersFromSnapshot()) Changed();
            return Selected.Count > 0;
        }

        /// <summary>Remove mortos/esgotados e inimigos ocultos na névoa (campeões mortos saem da seleção mas permanecem nos grupos para quando reviverem).</summary>
        public void Prune(SquadBattleSim sim)
        {
            if (sim == null) return;
            int before = Selected.Count;
            Selected.RemoveAll(id =>
            {
                var e = sim.GetAlive(id);
                return e == null || (e.Faction != Owner && !sim.IsVisibleTo(Owner, e));
            });
            for (int i = 0; i < 10; i++)
            {
                var g = _groups[i];
                g.RemoveAll(id => !IsValidGroupMember(sim, id));
                if (g.Count > MaxSelection) g.RemoveRange(MaxSelection, g.Count - MaxSelection);
            }
            if (before != Selected.Count) Changed();
        }

        public bool HasOwnedSelection(SquadBattleSim sim)
        {
            if (sim == null) return false;
            foreach (var id in Selected) { var e = sim.GetAlive(id); if (e != null && e.Faction == Owner && !e.IsResource) return true; }
            return false;
        }

        /// <summary>Entidade ativa do cartão de comando (Tab alterna subgrupos considerando herói, altitude e detector).</summary>
        public SquadEntity Primary(SquadBattleSim sim, int subgroupIndex = 0)
        {
            if (sim == null) return null;
            var ents = new List<SquadEntity>();
            foreach (var id in Selected) { var e = sim.GetAlive(id); if (e != null) ents.Add(e); }
            if (ents.Count == 0) return null;
            ents.Sort(CompareEntities);
            var keys = new List<string>();
            for (int i = 0; i < ents.Count; i++)
            {
                string k = SubgroupKeyOf(ents[i]);
                if (!keys.Contains(k)) keys.Add(k);
            }
            string key = keys[((subgroupIndex % keys.Count) + keys.Count) % keys.Count];
            for (int i = 0; i < ents.Count; i++)
            {
                if (SubgroupKeyOf(ents[i]) == key) return ents[i];
            }
            return null;
        }

        public List<string> SubgroupKeys(SquadBattleSim sim)
        {
            var list = new List<string>();
            if (sim == null) return list;
            var ents = new List<SquadEntity>();
            foreach (var id in Selected) { var e = sim.GetAlive(id); if (e != null) ents.Add(e); }
            ents.Sort(CompareEntities);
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
            if (sim == null || string.IsNullOrEmpty(roleKey)) return list;
            var ents = new List<SquadEntity>();
            foreach (var id in Selected)
            {
                var e = sim.GetAlive(id);
                if (e != null && e.Faction == Owner && !e.IsResource && (SubgroupKeyOf(e) == roleKey || e.RoleKey == roleKey)) ents.Add(e);
            }
            ents.Sort(CompareEntities);
            for (int i = 0; i < ents.Count; i++) list.Add(ents[i].Id);
            return list;
        }
    }

    /// <summary>Clique direito inteligente (smart command) igual ao WC3/SC, respeitando camadas Ground/Air/Cosmic.</summary>
    public static class SquadSmartCommand
    {
        public static SquadOrderType Issue(SquadBattleSim sim, IList<int> selected, SquadFaction owner, Vec2 point, int clickedId, bool queue)
        {
            if (sim == null || selected == null) return SquadOrderType.None;
            var clicked = sim.GetAlive(clickedId);
            if (clicked != null && !clicked.IsResource && clicked.Faction != owner && !sim.IsVisibleTo(owner, clicked)) clicked = null;
            var own = new List<int>();
            foreach (var id in selected)
            {
                var e = sim.GetAlive(id);
                if (e != null && e.Faction == owner && !own.Contains(id)) own.Add(id);
            }
            if (own.Count == 0) return SquadOrderType.None;

            bool isEnemy = clicked != null && !clicked.IsResource && SquadBattleSim.AreEnemies(owner, clicked.Faction);
            bool isAllyFollowTarget = clicked != null && !clicked.IsResource && clicked.IsUnitLike && !SquadBattleSim.AreEnemies(owner, clicked.Faction);

            SquadOrderType result = SquadOrderType.None;
            int buildingsRallied = 0;
            var movers = new List<int>();
            foreach (var id in own)
            {
                var e = sim.Get(id);
                if (e == null) continue;
                if (e.IsBuilding)
                {
                    sim.SetRally(e, clicked != null ? clicked.Pos : point, clicked != null ? clicked.Id : 0);
                    buildingsRallied++;
                    continue;
                }
                if (clicked != null && clicked.IsResource && e.IsWorker) { sim.IssueOrder(e, SquadOrder.Gather(clicked.Id), queue); result = SquadOrderType.Gather; continue; }
                if (clicked != null && clicked.IsBuilding && clicked.Building != null && clicked.Faction == owner && e.IsWorker)
                {
                    if (e.Carry > 0 && clicked.Building.IsDropoff) { sim.IssueOrder(e, SquadOrder.Return(), queue); result = SquadOrderType.ReturnCargo; continue; }
                    if ((!clicked.Building.IsDropoff || e.Carry == 0) && (clicked.UnderConstruction || clicked.Hp < clicked.MaxHp - 0.01f)) { sim.IssueOrder(e, SquadOrder.Repair(clicked.Id), queue); result = SquadOrderType.Repair; continue; }
                }
                if (isEnemy)
                {
                    if (sim.CanHitDomain(e, clicked))
                    {
                        sim.IssueOrder(e, SquadOrder.Attack(clicked.Id), queue);
                        result = SquadOrderType.Attack;
                        continue;
                    }
                    // Nao emite Attack contra alvo em camada inacessivel (ex.: Cosmic para tropa terrestre); preserva TargetId para perseguicao.
                    movers.Add(id);
                    continue;
                }
                // Nao emite ordem de seguir a si mesmo ao clicar com o botao direito na propria unidade.
                if (isAllyFollowTarget && id == clicked.Id) continue;
                movers.Add(id);
            }
            if (movers.Count > 0)
            {
                // SquadOrderType permanece estavel (sem valor Follow em SquadEntity.cs); emite Move mantendo TargetId para seguir aliado ou perseguir alvo movel na simulacao.
                SquadOrder moveOrder = isEnemy || isAllyFollowTarget
                    ? new SquadOrder { Type = SquadOrderType.Move, Point = clicked.Pos, TargetId = clicked.Id }
                    : SquadOrder.Move(point);
                sim.IssueGroupOrder(movers, moveOrder, queue);
                if (result == SquadOrderType.None) result = SquadOrderType.Move;
            }
            if (result == SquadOrderType.None && buildingsRallied > 0)
            {
                // SquadOrderType nao possui entrada Rally; retorna None para indicar que nenhuma unidade recebeu ordem (apenas rally foi definido).
                return SquadOrderType.None;
            }
            return result;
        }
    }
}
