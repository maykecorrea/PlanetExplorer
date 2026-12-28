using System;
using System.Collections.Generic;
using PlanetDiscover.Core.Base;

namespace PlanetDiscover.Core.SquadBattle
{
    /// <summary>
    /// Extensão dedicada ao Modo RTS de Terra Nova:
    /// ações rápidas de Base (Montar/Evoluir Base, Robô Minerador, Soldado, Torre),
    /// comandos exclusivos para tropas produzidas pela Base (nunca sequestram o Esquadrão de Heróis),
    /// e movimentação livre contínua do Esquadrão de Heróis.
    /// </summary>
    public sealed partial class SquadBattleSim
    {
        public const int BaseCarryOrganic = 6;

        public bool IsTerraNovaMode;
        public TerraNovaRtsTutorialState TerraNovaTutorial;

        public SquadEntity GetMainBase(SquadFaction faction)
        {
            foreach (var e in Entities)
                if (e.Alive && e.Faction == faction && e.IsBuilding && e.Building != null && e.Building.IsMain)
                    return e;
            return null;
        }

        public SquadEntity GetEnemyMainBase(SquadFaction humanFaction)
        {
            var enemy = humanFaction == SquadFaction.Expedition ? SquadFaction.Void : SquadFaction.Expedition;
            return GetMainBase(enemy);
        }

        public SquadEntity GetBarracks(SquadFaction faction)
        {
            string barracksId = SquadCatalog.BarracksOf(faction);
            foreach (var e in Entities)
                if (e.Alive && e.Faction == faction && e.IsBuilding && e.DefId == barracksId)
                    return e;
            return null;
        }

        /// <summary>
        /// Passo 1 / Botão Rápido: estabelece/evolui o Centro de Comando ou Quartel da Base.
        /// </summary>
        public bool TryQuickEstablishOrUpgradeBase(SquadFaction faction, out string feedback)
        {
            var main = GetMainBase(faction);
            if (main == null)
            {
                feedback = "Centro de Comando não encontrado.";
                return false;
            }

            // Se ainda estiver no Passo 1 do tutorial de Terra Nova, ativa/evolui o Quartel ou Cidadela imediatamente
            var r = TryUpgradeStructure(faction, SquadStructureBranch.Citadel);
            if (r == SquadCommandResult.Ok)
            {
                TerraNovaTutorial?.NotifyBaseEstablished();
                feedback = $"Centro de Comando evoluído para Nv.{Player(faction).GetStructureLevel(SquadStructureBranch.Citadel)}!";
                return true;
            }

            var r2 = TryUpgradeStructure(faction, SquadStructureBranch.GroundBarracks);
            if (r2 == SquadCommandResult.Ok)
            {
                TerraNovaTutorial?.NotifyBaseEstablished();
                feedback = $"Quartel evoluído para Nv.{Player(faction).GetStructureLevel(SquadStructureBranch.GroundBarracks)}!";
                return true;
            }

            // Fallback: se ambos já estão no máximo ou sem recurso suficiente no tutorial, garante ativação do Passo 1
            if (TerraNovaTutorial != null && TerraNovaTutorial.Step == TerraNovaTutorialStep.Step1_BuildBase)
            {
                var p = Player(faction);
                p.Minerals += 80;
                p.Organic += 40;
                TerraNovaTutorial.NotifyBaseEstablished();
                Emit(new SquadEvent { Type = SquadEventType.StructureUpgraded, SourceId = main.Id, Point = main.Pos, Faction = faction, Text = "Base Ativada" });
                feedback = "Centro de Comando operacional! Pronto para construir Robôs Mineradores.";
                return true;
            }

            feedback = SquadCommandResultText.Pt(r);
            return false;
        }

        /// <summary>
        /// Passo 2 / Botão Rápido: treina um Robô Minerador na Base e despacha automaticamente para coletar.
        /// </summary>
        public bool TryQuickTrainMinerRobot(SquadFaction faction, out string feedback)
        {
            var main = GetMainBase(faction);
            if (main == null)
            {
                feedback = "Base principal não encontrada.";
                return false;
            }
            string workerId = SquadCatalog.WorkerOf(faction);
            var res = TryTrain(main, workerId);
            if (res == SquadCommandResult.Ok)
            {
                TerraNovaTutorial?.NotifyMinerBuilt();
                feedback = "Robô Minerador em produção na Base!";
                return true;
            }
            feedback = SquadCommandResultText.Pt(res);
            return false;
        }

        /// <summary>
        /// Passo 3 / Botão Rápido: treina um Soldado de linha de frente no Quartel.
        /// </summary>
        public bool TryQuickTrainSoldier(SquadFaction faction, out string feedback)
        {
            var barracks = GetBarracks(faction) ?? GetMainBase(faction);
            if (barracks == null)
            {
                feedback = "Quartel não encontrado.";
                return false;
            }

            // Prioriza tropas desbloqueadas e treinaveis (incluindo taticas/frontline), respeitando nivel estrutural
            string soldierId = SquadCatalog.Unit("anu_cls_sucateiro") != null ? "anu_cls_sucateiro" : SquadCatalog.ExpMelee;
            string[] preferredOrder =
            {
                "anu_cls_vanguarda",
                "anu_cls_sucateiro",
                "anu_inf_stealth",
                "anu_aa_orbital_flak",
                "anu_cls_atirador_fotons",
                SquadCatalog.ExpMelee
            };
            SquadCommandResult bestResult = SquadCommandResult.Invalid;
            string chosenId = null;

            for (int p = 0; p < preferredOrder.Length; p++)
            {
                string cand = preferredOrder[p];
                if (SquadCatalog.Unit(cand) == null) continue;
                var check = CanTrain(barracks, cand);
                if (check == SquadCommandResult.Ok)
                {
                    chosenId = cand;
                    bestResult = check;
                    break;
                }
            }

            if (chosenId == null && barracks.Building?.Trains != null && barracks.Building.Trains.Length > 0)
            {
                for (int i = 0; i < barracks.Building.Trains.Length; i++)
                {
                    string cand = barracks.Building.Trains[i];
                    var u = SquadCatalog.Unit(cand);
                    if (u == null || u.Role == SquadUnitRole.Worker) continue;
                    var check = CanTrain(barracks, cand);
                    if (check == SquadCommandResult.Ok)
                    {
                        chosenId = cand;
                        bestResult = check;
                        break;
                    }
                    if (bestResult == SquadCommandResult.Invalid) bestResult = check;
                }
                if (chosenId == null) chosenId = barracks.Building.Trains[0];
            }

            soldierId = chosenId ?? soldierId;
            var res = TryTrain(barracks, soldierId);
            if (res == SquadCommandResult.Ok)
            {
                TerraNovaTutorial?.NotifySoldierTrained();
                var uDef = SquadCatalog.Unit(soldierId);
                feedback = $"Soldado ({uDef?.NamePt ?? "Vanguarda"}) em treinamento!";
                return true;
            }
            feedback = SquadCommandResultText.Pt(res == SquadCommandResult.Invalid && bestResult != SquadCommandResult.Invalid ? bestResult : res);
            return false;
        }

        /// <summary>
        /// Botão Rápido: evolui as Torres de Defesa da Base.
        /// </summary>
        public bool TryQuickBuildDefenseTower(SquadFaction faction, out string feedback)
        {
            var res = TryUpgradeStructure(faction, SquadStructureBranch.Tower);
            if (res == SquadCommandResult.Ok)
            {
                feedback = $"Torres de Defesa evoluídas para Nv.{Player(faction).GetStructureLevel(SquadStructureBranch.Tower)}!";
                return true;
            }
            feedback = SquadCommandResultText.Pt(res);
            return false;
        }

        /// <summary>
        /// Coleta apenas tropas de combate produzidas pela Base (EXCLUI Heróis e Robôs Mineradores!).
        /// Assim o Esquadrão de Heróis mantém 100% de movimento livre independente das ordens da Base.
        /// </summary>
        public List<int> GetBaseCombatTroopIds(SquadFaction faction)
        {
            var list = new List<int>();
            foreach (var e in Entities)
            {
                if (!e.Alive || e.Faction != faction) continue;
                if (e.Kind != SquadEntityKind.Unit) continue; // exclui Heróis (Hero), Construções e Recursos
                if (e.IsWorker) continue;
                list.Add(e.Id);
            }
            return list;
        }

        /// <summary>
        /// Passo 4 / Botão Rápido: envia todas as tropas da Base para atacar a Base Inimiga (Heróis mantêm movimento livre).
        /// </summary>
        public int CommandBaseTroopsAttackEnemyBase(SquadFaction faction)
        {
            var enemyBase = GetEnemyMainBase(faction);
            Vec2 targetPos = enemyBase != null
                ? enemyBase.Pos
                : (ActiveMap != null ? ActiveMap.VoidStart : new Vec2(138f, 138f));

            var troops = GetBaseCombatTroopIds(faction);
            if (troops.Count > 0)
                IssueGroupOrder(troops, SquadOrder.AttackMove(targetPos), queue: false);

            // Atualiza ponto de encontro do Quartel/Base para o avanço
            var barracks = GetBarracks(faction);
            if (barracks != null) SetRally(barracks, targetPos, enemyBase != null ? enemyBase.Id : 0);

            TerraNovaTutorial?.NotifyAttackCommandIssued();
            Alert(faction, troops.Count > 0
                ? LocalizationCatalog.T(
                    $"[ATAQUE] {troops.Count} tropas avançando contra a Base Inimiga!",
                    $"[ATTACK] {troops.Count} troops advancing against the Enemy Base!")
                : LocalizationCatalog.T(
                    "[ATAQUE] Ponto de ataque marcado na Base Inimiga! Novas tropas avançarão automaticamente.",
                    "[ATTACK] Attack point marked on the Enemy Base! New troops will advance automatically."));
            return troops.Count;
        }

        /// <summary>
        /// Botão Rápido: recua as tropas da Base para defender o perímetro da Base aliada (Heróis mantêm movimento livre).
        /// </summary>
        public int CommandBaseTroopsDefendBase(SquadFaction faction)
        {
            var myBase = GetMainBase(faction);
            Vec2 defendPos = myBase != null
                ? myBase.Pos + new Vec2(10f, 10f)
                : (ActiveMap != null ? ActiveMap.ExpeditionStart + new Vec2(10f, 10f) : new Vec2(40f, 40f));

            var troops = GetBaseCombatTroopIds(faction);
            if (troops.Count > 0)
                IssueGroupOrder(troops, SquadOrder.AttackMove(defendPos), queue: false);

            var barracks = GetBarracks(faction);
            if (barracks != null) SetRally(barracks, defendPos, 0);

            Alert(faction, troops.Count > 0
                ? LocalizationCatalog.T(
                    $"[DEFESA] {troops.Count} tropas recuando para defender a Base!",
                    $"[DEFENSE] {troops.Count} troops falling back to defend the Base!")
                : LocalizationCatalog.T(
                    "[DEFESA] Perímetro defensivo definido na Base.",
                    "[DEFENSE] Defensive perimeter set at the Base."));
            return troops.Count;
        }

        /// <summary>
        /// Botão Rápido: ordena que as tropas da Base escoltem e lutem ao lado do Herói líder!
        /// </summary>
        public int CommandBaseTroopsFollowHero(SquadFaction faction, int leadHeroId)
        {
            SquadEntity hero = leadHeroId != 0 ? GetAlive(leadHeroId) : null;
            if (hero == null)
            {
                foreach (var e in Entities)
                    if (e.Alive && e.Faction == faction && e.IsHero) { hero = e; break; }
            }
            if (hero == null) return 0;

            var troops = GetBaseCombatTroopIds(faction);
            if (troops.Count > 0)
                IssueGroupOrder(troops, SquadOrder.AttackMove(hero.Pos), queue: false);

            var barracks = GetBarracks(faction);
            if (barracks != null) SetRally(barracks, hero.Pos, hero.Id);

            Alert(faction, troops.Count > 0
                ? LocalizationCatalog.T(
                    $"[ESCOLTA] {troops.Count} tropas reagrupando com {hero.NamePt}!",
                    $"[ESCORT] {troops.Count} troops regrouping with {hero.NamePt}!")
                : LocalizationCatalog.T(
                    $"[ESCOLTA] Novas tropas irão escoltar {hero.NamePt}!",
                    $"[ESCORT] New troops will escort {hero.NamePt}!"));
            return troops.Count;
        }

        /// <summary>
        /// Movimento livre em tempo real do Esquadrão de Heróis (WASD), 100% independente das ordens RTS das tropas da Base.
        /// Os Heróis lutam automaticamente contra inimigos próximos assim que param ou ao entrar no alcance.
        /// </summary>
        public bool MoveHeroSquadFreely(SquadFaction faction, IList<int> heroIds, Vec2 worldDir, float dt)
        {
            if (heroIds == null || heroIds.Count == 0 || dt <= 0f) return false;
            float len = worldDir.Length;
            if (len < 0.01f) return false;
            Vec2 dir = worldDir * (1f / len);

            int moved = 0;
            for (int i = 0; i < heroIds.Count; i++)
            {
                var h = GetAlive(heroIds[i]);
                if (h == null || h.Faction != faction || h.StunTimer > 0f) continue;

                // Pequeno deslocamento de formação para os heróis não empilharem
                float speed = h.Unit != null ? h.Unit.MoveSpeed * 1.15f : 5.4f;
                Vec2 step = dir * (speed * dt);
                Vec2 next = h.Pos + step;
                float margin = 2.5f;
                float maxW = Grid.Width * SquadGrid.TileSize - margin;
                float maxH = Grid.Height * SquadGrid.TileSize - margin;
                next.X = Math.Max(margin, Math.Min(maxW, next.X));
                next.Z = Math.Max(margin, Math.Min(maxH, next.Z));

                if (Grid.IsWalkableWorld(next))
                {
                    h.Pos = next;
                }
                else
                {
                    // Tenta deslizar em X ou Z separadamente
                    var tryX = new Vec2(next.X, h.Pos.Z);
                    var tryZ = new Vec2(h.Pos.X, next.Z);
                    if (Grid.IsWalkableWorld(tryX)) h.Pos = tryX;
                    else if (Grid.IsWalkableWorld(tryZ)) h.Pos = tryZ;
                }

                h.Velocity = dir * speed;
                h.FacingDeg = (float)(Math.Atan2(dir.X, dir.Z) * (180.0 / Math.PI));
                // Cancela ordem de movimento antiga para o herói obedecer imediatamente ao controle livre
                if (h.Order.Type == SquadOrderType.Move || h.Order.Type == SquadOrderType.AttackMove || h.Order.Type == SquadOrderType.Patrol)
                {
                    h.Order = new SquadOrder();
                    h.Path.Clear();
                }
                moved++;
            }
            return moved > 0;
        }
    }
}
