using System;
using System.Collections.Generic;
using PlanetDiscover.Core.Combat;
using PlanetDiscover.Core.Quests;

namespace PlanetDiscover.Core.Items
{
    /// <summary>
    /// Resumo do pacote de testes QA aplicado a uma conta/sessão (classes, equipamentos, moeda, pontos e mochila infinita).
    /// </summary>
    public sealed class QaSandboxGrantSummary
    {
        public int ClassesUnlocked;
        public int EquipmentAdded;
        public int TotalEquipmentCatalogCount;
        public int Gold;
        public int StatPoints;
        public int JobPoints;
        public bool InfiniteBackpack;
    }

    /// <summary>
    /// Regras puras (Core) para habilitar o pacote completo de testes QA na conta autorizada:
    /// - Todas as classes Arcana (22) + Classe Especial Arconte do Éter + todos os Jobs base;
    /// - Mochila infinita (sem limite de peso, slots nem altura fixa 10×8);
    /// - Todos os equipamentos de armas, escudos, armas ocultas e armaduras em geral (excluindo poções, comidas, joias/anéis/colares, gemas, pets e peças de nave);
    /// - 9.999.999 de Soberanos (ouro), 9.999.999 Pontos de Status e 9.999.999 JB (Job Points) em todas as classes.
    /// </summary>
    public static class QaSandboxAccountGrantRules
    {
        public const string QaTesterEmail = "2@gmail.com";
        public const int QaGrantAmount = 9999999;
        public const int InfiniteMaxSlots = 999999;
        public const float InfiniteMaxWeight = 9999999f;

        public static bool IsQaTesterEmail(string email)
        {
            return !string.IsNullOrWhiteSpace(email)
                && string.Equals(email.Trim(), QaTesterEmail, StringComparison.OrdinalIgnoreCase);
        }

        /// <summary>
        /// Retorna true apenas para armas, escudos, armas ocultas e armaduras equipáveis pelo personagem.
        /// Exclui estritamente poções, comidas, anéis, colares, acessórios/joias, gemas, mochilas, pets e peças de nave.
        /// </summary>
        public static bool IsQaGrantEquipment(ItemDefinition def)
        {
            if (def == null || string.IsNullOrWhiteSpace(def.Id)) return false;
            if (def.Category != ItemCategory.Equipment) return false;
            if (def.IsMedicalSupply) return false;
            if (GemSocketManager.IsGem(def.Id)) return false;

            switch (def.EquipSlot)
            {
                case EquipmentSlot.Weapon:
                case EquipmentSlot.Shield:
                case EquipmentSlot.HiddenWeapon:
                case EquipmentSlot.Armor:
                case EquipmentSlot.Headpiece:
                case EquipmentSlot.Forearm:
                case EquipmentSlot.Arm:
                case EquipmentSlot.Gloves:
                case EquipmentSlot.LegShinKnee:
                case EquipmentSlot.Feet:
                    return true;
                default:
                    return false;
            }
        }

        /// <summary>Lista determinística e ordenada de todos os IDs de armas, escudos e armaduras do catálogo oficial.</summary>
        public static List<string> GetAllQaEquipmentItemIds()
        {
            var ids = new List<string>();
            var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (var def in ItemCatalog.All)
            {
                if (!IsQaGrantEquipment(def)) continue;
                if (seen.Add(def.Id))
                    ids.Add(def.Id);
            }
            ids.Sort(StringComparer.Ordinal);
            return ids;
        }

        /// <summary>Lista de todas as classes Arcana jogáveis (22 oficiais + Arconte do Éter).</summary>
        public static List<string> GetAllUnlockableArcanaClassIds()
        {
            var result = new List<string>();
            var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var allClasses = AetherChroniclesCatalog.AllClasses;
            if (allClasses != null)
            {
                for (int i = 0; i < allClasses.Count; i++)
                {
                    var cls = allClasses[i];
                    if (cls != null && !string.IsNullOrWhiteSpace(cls.Id) && seen.Add(cls.Id))
                        result.Add(cls.Id);
                }
            }
            if (!string.IsNullOrWhiteSpace(SpecialCosmicMageClassSystem.ClassId)
                && seen.Add(SpecialCosmicMageClassSystem.ClassId))
            {
                result.Add(SpecialCosmicMageClassSystem.ClassId);
            }
            return result;
        }

        /// <summary>
        /// Aplica o pacote QA completo de forma idempotente (não duplica equipamentos já possuídos ou equipados).
        /// </summary>
        public static QaSandboxGrantSummary ApplyQaSandboxGrant(
            InventorySystem inventory,
            SideQuestProgressState sideQuests,
            IList<CombatUnitState> squad,
            IList<CombatUnitState> reserveSquad = null)
        {
            var summary = new QaSandboxGrantSummary
            {
                Gold = QaGrantAmount,
                StatPoints = QaGrantAmount,
                JobPoints = QaGrantAmount,
                InfiniteBackpack = true
            };

            // 1. Todas as classes Arcana (22 + Arconte do Éter)
            var classIds = GetAllUnlockableArcanaClassIds();
            if (sideQuests != null)
            {
                for (int i = 0; i < classIds.Count; i++)
                {
                    if (!sideQuests.IsClassUnlocked(classIds[i]))
                        summary.ClassesUnlocked++;
                    sideQuests.UnlockClass(classIds[i]);
                }
            }

            // 2. Equipamentos já vestidos no grupo (para evitar duplicata se o jogador já equipou a peça)
            var equippedIds = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            ApplyUnitProgressionGrants(squad, equippedIds);
            ApplyUnitProgressionGrants(reserveSquad, equippedIds);

            // 3. Mochila infinita + 9.999.999 Soberanos + todas as armas, escudos e armaduras
            var equipIds = GetAllQaEquipmentItemIds();
            summary.TotalEquipmentCatalogCount = equipIds.Count;
            if (inventory != null)
            {
                inventory.InfiniteBackpack = true;
                inventory.MaxSlots = Math.Max(inventory.MaxSlots, InfiniteMaxSlots);
                inventory.MaxWeight = Math.Max(inventory.MaxWeight, InfiniteMaxWeight);
                inventory.Gold = Math.Max(inventory.Gold, QaGrantAmount);
                inventory.EnsureGridSynchronized();
                inventory.TryClaimOverflowMailbox();

                for (int i = 0; i < equipIds.Count; i++)
                {
                    string id = equipIds[i];
                    if (inventory.GetCount(id) > 0 || equippedIds.Contains(id))
                        continue;
                    if (inventory.AddItem(id, 1))
                        summary.EquipmentAdded++;
                }

                summary.Gold = inventory.Gold;
            }

            return summary;
        }

        private static void ApplyUnitProgressionGrants(IList<CombatUnitState> units, HashSet<string> equippedIds)
        {
            if (units == null) return;
            var allJobs = (JobType[])Enum.GetValues(typeof(JobType));
            for (int i = 0; i < units.Count; i++)
            {
                var unit = units[i];
                if (unit == null) continue;

                foreach (var eqId in unit.EnumerateEquippedItemIds())
                {
                    if (!string.IsNullOrWhiteSpace(eqId))
                        equippedIds.Add(eqId);
                }

                if (!unit.IsPlayerTeam) continue;

                unit.UnspentAttributePoints = Math.Max(unit.UnspentAttributePoints, QaGrantAmount);
                unit.JobPoints = Math.Max(unit.JobPoints, QaGrantAmount);

                if (unit.StudiedUnlockedJobs == null)
                    unit.StudiedUnlockedJobs = new List<JobType>();

                for (int j = 0; j < allJobs.Length; j++)
                {
                    var jt = allJobs[j];
                    if (!unit.StudiedUnlockedJobs.Contains(jt))
                        unit.StudiedUnlockedJobs.Add(jt);

                    var prog = unit.GetOrCreateJobProgress(jt);
                    prog.AvailableJp = Math.Max(prog.AvailableJp, QaGrantAmount);
                    prog.TotalJpEarned = Math.Max(prog.TotalJpEarned, QaGrantAmount);
                    if (prog.JobLevel < 8)
                        prog.JobLevel = 8;
                }

                var allArcana = AetherChroniclesCatalog.AllClasses;
                for (int c = 0; c < allArcana.Count; c++)
                {
                    var cls = allArcana[c];
                    if (cls == null || string.IsNullOrWhiteSpace(cls.Id)) continue;
                    var arcProg = unit.GetOrCreateArcanaClassProgress(cls.Id);
                    arcProg.TotalJpEarned = Math.Max(arcProg.TotalJpEarned, QaGrantAmount);
                    if (arcProg.MasteryLevel < 8)
                        arcProg.MasteryLevel = 8;
                }
            }
        }
    }
}
