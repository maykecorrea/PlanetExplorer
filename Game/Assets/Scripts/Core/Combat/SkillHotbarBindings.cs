using System;
using System.Collections.Generic;

namespace PlanetDiscover.Core.Combat
{
    /// <summary>
    /// Vínculos livres entre as skills desbloqueadas e os 8 slots (hotkeys 1–8) da barra, por personagem.
    /// Regras:
    /// - Skill aprendida entra sozinha no próximo slot livre (<see cref="Sync"/>).
    /// - Escolher um slot ocupado troca de lugar (se a skill já estava em outro slot) ou substitui.
    /// - Save antigo (HotbarVersion 0): a ordem fixa antiga vira os vínculos iniciais (só as skills desbloqueadas).
    /// Lógica pura (sem Unity): testável em EditMode.
    /// </summary>
    public static class SkillHotbarBindings
    {
        public const int SlotCount = 8;
        public const int CurrentVersion = 1;

        public static bool IsUnlockedFor(CombatUnitState unit, ArcanaSkillEntry sk, int poolIndex)
        {
            if (sk == null || string.IsNullOrEmpty(sk.Id)) return false;
            if (ClassSkillBarAndCooldownSystem.IsBasicFreeSkill(sk.Id, poolIndex, sk.MpCost)) return true;
            if (GenesisRootsSkill.IsSkillId(sk.Id)) return GenesisRootsSkill.IsUnlocked(unit);
            return unit != null && unit.GetSkillRank(sk.Id) > 0;
        }

        public static int IndexOfSkill(List<ArcanaSkillEntry> pool, string skillId)
        {
            if (pool == null || string.IsNullOrEmpty(skillId)) return -1;
            for (int i = 0; i < pool.Count; i++)
                if (pool[i] != null && string.Equals(pool[i].Id, skillId, StringComparison.OrdinalIgnoreCase)) return i;
            return -1;
        }

        private static bool ContainsId(List<string> list, string id)
        {
            if (list == null || string.IsNullOrEmpty(id)) return false;
            for (int i = 0; i < list.Count; i++)
                if (string.Equals(list[i], id, StringComparison.OrdinalIgnoreCase)) return true;
            return false;
        }

        private static void EnsureShape(CombatUnitState unit)
        {
            if (unit.HotbarSkillIds == null) unit.HotbarSkillIds = new List<string>(SlotCount);
            while (unit.HotbarSkillIds.Count < SlotCount) unit.HotbarSkillIds.Add("");
            if (unit.HotbarSkillIds.Count > SlotCount) unit.HotbarSkillIds.RemoveRange(SlotCount, unit.HotbarSkillIds.Count - SlotCount);
            for (int i = 0; i < SlotCount; i++) if (unit.HotbarSkillIds[i] == null) unit.HotbarSkillIds[i] = "";
            if (unit.HotbarKnownSkillIds == null) unit.HotbarKnownSkillIds = new List<string>();
        }

        /// <summary>Id da skill no slot (vazio = "").</summary>
        public static string GetBoundId(CombatUnitState unit, int slot)
        {
            if (unit == null || unit.HotbarSkillIds == null || slot < 0 || slot >= unit.HotbarSkillIds.Count) return "";
            return unit.HotbarSkillIds[slot] ?? "";
        }

        /// <summary>Em qual slot a skill está (-1 = fora da barra).</summary>
        public static int FindSlot(CombatUnitState unit, string skillId)
        {
            if (unit == null || unit.HotbarSkillIds == null || string.IsNullOrEmpty(skillId)) return -1;
            for (int i = 0; i < unit.HotbarSkillIds.Count && i < SlotCount; i++)
                if (string.Equals(unit.HotbarSkillIds[i], skillId, StringComparison.OrdinalIgnoreCase)) return i;
            return -1;
        }

        /// <summary>
        /// Migra (save antigo), limpa vínculos inválidos (skill fora da classe/bloqueada/duplicada) e põe
        /// skills recém-desbloqueadas no próximo slot livre. Idempotente e barato (chamado todo frame pelo HUD).
        /// <paramref name="autoFillCount"/> limita quantas entradas iniciais do pool entram sozinhas no Sync
        /// (as extras de cura/ofício/espécie continuam 100% selecionáveis no picker e entram sozinhas no 1º upgrade via <see cref="BindNewlyLearnedSkill"/>).
        /// </summary>
        public static void Sync(CombatUnitState unit, List<ArcanaSkillEntry> pool, int autoFillCount = -1)
        {
            if (unit == null || pool == null) return;
            EnsureShape(unit);
            int autoLimit = autoFillCount >= 0 ? Math.Min(autoFillCount, pool.Count) : pool.Count;

            if (unit.HotbarVersion < CurrentVersion)
            {
                // Migração: a ordem fixa antiga vira os vínculos iniciais; só o que já está desbloqueado.
                for (int i = 0; i < SlotCount; i++) unit.HotbarSkillIds[i] = "";
                unit.HotbarKnownSkillIds.Clear();
                for (int i = 0; i < SlotCount && i < autoLimit; i++)
                {
                    var sk = pool[i];
                    if (!IsUnlockedFor(unit, sk, i)) continue;
                    unit.HotbarSkillIds[i] = sk.Id;
                    unit.HotbarKnownSkillIds.Add(sk.Id);
                }
                unit.HotbarVersion = CurrentVersion;
            }

            // Vínculos inválidos saem (e voltam a ser "novos" para entrar sozinhos quando valerem de novo).
            for (int i = 0; i < SlotCount; i++)
            {
                string id = unit.HotbarSkillIds[i];
                if (string.IsNullOrEmpty(id)) continue;
                int idx = IndexOfSkill(pool, id);
                bool valid = idx >= 0 && IsUnlockedFor(unit, pool[idx], idx);
                if (valid)
                    for (int j = 0; j < i; j++)
                        if (string.Equals(unit.HotbarSkillIds[j], id, StringComparison.OrdinalIgnoreCase)) { valid = false; break; }
                if (!valid)
                {
                    unit.HotbarSkillIds[i] = "";
                    if (idx < 0 || !IsUnlockedFor(unit, pool[idx], idx)) RemoveId(unit.HotbarKnownSkillIds, id);
                }
            }

            // Skill nova da classe (desbloqueada e nunca oferecida) -> próximo slot livre.
            // Raízes da Gênese também entra sozinha no 1º slot livre na 1ª sincronização (inclusive em saves antigos).
            for (int p = 0; p < pool.Count; p++)
            {
                var sk = pool[p];
                if (p >= autoLimit && !GenesisRootsSkill.IsSkillId(sk?.Id)) continue;
                if (!IsUnlockedFor(unit, sk, p)) continue;
                if (ContainsId(unit.HotbarKnownSkillIds, sk.Id)) continue;
                unit.HotbarKnownSkillIds.Add(sk.Id);
                if (FindSlot(unit, sk.Id) >= 0) continue;
                int free = FirstFreeSlot(unit);
                if (free >= 0) unit.HotbarSkillIds[free] = sk.Id;
            }
        }

        private static void RemoveId(List<string> list, string id)
        {
            for (int i = list.Count - 1; i >= 0; i--)
                if (string.Equals(list[i], id, StringComparison.OrdinalIgnoreCase)) list.RemoveAt(i);
        }

        public static int FirstFreeSlot(CombatUnitState unit)
        {
            if (unit == null || unit.HotbarSkillIds == null) return -1;
            for (int i = 0; i < SlotCount && i < unit.HotbarSkillIds.Count; i++)
                if (string.IsNullOrEmpty(unit.HotbarSkillIds[i])) return i;
            return -1;
        }

        /// <summary>
        /// Põe a skill no slot. Se ela já estava em outro slot, os dois trocam de lugar;
        /// senão substitui a que estava lá (que sai da barra, continua aprendida).
        /// </summary>
        public static bool Assign(CombatUnitState unit, List<ArcanaSkillEntry> pool, int slot, string skillId, int autoFillCount = -1)
        {
            if (unit == null || pool == null || slot < 0 || slot >= SlotCount || string.IsNullOrEmpty(skillId)) return false;
            Sync(unit, pool, autoFillCount);
            int idx = IndexOfSkill(pool, skillId);
            if (idx < 0 || !IsUnlockedFor(unit, pool[idx], idx)) return false;
            string canonical = pool[idx].Id;

            int from = FindSlot(unit, canonical);
            if (from == slot) return true;
            string displaced = unit.HotbarSkillIds[slot] ?? "";
            unit.HotbarSkillIds[slot] = canonical;
            if (from >= 0) unit.HotbarSkillIds[from] = displaced; // troca
            if (!ContainsId(unit.HotbarKnownSkillIds, canonical)) unit.HotbarKnownSkillIds.Add(canonical);
            return true;
        }

        /// <summary>Esvazia o slot (a skill continua aprendida e não volta sozinha).</summary>
        public static bool Clear(CombatUnitState unit, int slot)
        {
            if (unit == null || slot < 0 || slot >= SlotCount) return false;
            EnsureShape(unit);
            if (string.IsNullOrEmpty(unit.HotbarSkillIds[slot])) return false;
            unit.HotbarSkillIds[slot] = "";
            return true;
        }

        /// <summary>
        /// Chamado na 1ª vez que uma magia ativa é habilitada (rank 0 → 1) ou ao equipar rápido:
        /// coloca automaticamente no primeiro espaço vazio da barra (slots 1–8), se houver.
        /// Retorna o índice 0..7 atribuído (ou o slot onde já estava), ou -1 se a barra estiver cheia / fora do pool.
        /// </summary>
        public static int BindNewlyLearnedSkill(CombatUnitState unit, string skillId)
        {
            if (unit == null || string.IsNullOrEmpty(skillId)) return -1;
            var pool = ClassSkillBarAndCooldownSystem.ResolveSkillPool(unit, null, out _, out _, out int primaryCount);
            if (pool == null) return -1;
            Sync(unit, pool, primaryCount);
            int idx = IndexOfSkill(pool, skillId);
            if (idx < 0 || !IsUnlockedFor(unit, pool[idx], idx)) return -1;
            string canonical = pool[idx].Id;
            int existing = FindSlot(unit, canonical);
            if (existing >= 0) return existing;
            int free = FirstFreeSlot(unit);
            if (free < 0) return -1;
            unit.HotbarSkillIds[free] = canonical;
            if (!ContainsId(unit.HotbarKnownSkillIds, canonical))
                unit.HotbarKnownSkillIds.Add(canonical);
            return free;
        }
    }
}
