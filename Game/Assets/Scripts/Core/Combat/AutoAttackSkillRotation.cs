using System;
using System.Collections.Generic;

namespace PlanetDiscover.Core.Combat
{
    /// <summary>
    /// Per-character ordered list of class-bar skill IDs to weave into auto-attack.
    /// Pure C# model with pipe-delimited serialization and case-insensitive ID matching.
    /// </summary>
    public sealed class AutoAttackSkillRotationConfig
    {
        public const string PrefKeyPrefix = "pd.combat.autoAttackRotation.v1.";

        public List<string> OrderedSkillIds { get; } = new List<string>();

        public int Count => OrderedSkillIds.Count;

        public bool IsEnabled(string skillId) => IndexOf(skillId) >= 0;

        public int IndexOf(string skillId)
        {
            if (string.IsNullOrWhiteSpace(skillId))
                return -1;

            string trimmed = skillId.Trim();
            for (int i = 0; i < OrderedSkillIds.Count; i++)
            {
                string existing = OrderedSkillIds[i];
                if (string.IsNullOrWhiteSpace(existing))
                    continue;

                if (string.Equals(existing.Trim(), trimmed, StringComparison.OrdinalIgnoreCase))
                    return i;
            }

            return -1;
        }

        public bool ToggleSkill(string skillId)
        {
            if (string.IsNullOrWhiteSpace(skillId))
                return false;

            int idx = IndexOf(skillId);
            if (idx >= 0)
            {
                OrderedSkillIds.RemoveAt(idx);
                return false;
            }

            OrderedSkillIds.Add(skillId.Trim());
            return true;
        }

        public bool SetSkillEnabled(string skillId, bool enabled)
        {
            if (string.IsNullOrWhiteSpace(skillId))
                return false;

            int idx = IndexOf(skillId);
            if (enabled)
            {
                if (idx >= 0)
                    return false;

                OrderedSkillIds.Add(skillId.Trim());
                return true;
            }

            if (idx < 0)
                return false;

            OrderedSkillIds.RemoveAt(idx);
            return true;
        }

        public bool MoveUp(string skillId)
        {
            int idx = IndexOf(skillId);
            if (idx <= 0)
                return false;

            string temp = OrderedSkillIds[idx - 1];
            OrderedSkillIds[idx - 1] = OrderedSkillIds[idx];
            OrderedSkillIds[idx] = temp;
            return true;
        }

        public bool MoveDown(string skillId)
        {
            int idx = IndexOf(skillId);
            if (idx < 0 || idx >= OrderedSkillIds.Count - 1)
                return false;

            string temp = OrderedSkillIds[idx + 1];
            OrderedSkillIds[idx + 1] = OrderedSkillIds[idx];
            OrderedSkillIds[idx] = temp;
            return true;
        }

        public bool MoveToIndex(string skillId, int targetIndex)
        {
            int idx = IndexOf(skillId);
            if (idx < 0 || OrderedSkillIds.Count <= 1)
                return false;

            int clamped = targetIndex;
            if (clamped < 0)
                clamped = 0;
            else if (clamped >= OrderedSkillIds.Count)
                clamped = OrderedSkillIds.Count - 1;

            if (clamped == idx)
                return false;

            string item = OrderedSkillIds[idx];
            OrderedSkillIds.RemoveAt(idx);
            OrderedSkillIds.Insert(clamped, item);
            return true;
        }

        public void EnableAllInOrder(IList<ClassSkillBarSlotData> slots)
        {
            OrderedSkillIds.Clear();
            if (slots == null || slots.Count == 0)
                return;

            var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            for (int i = 0; i < slots.Count; i++)
            {
                ClassSkillBarSlotData slot = slots[i];
                if (slot == null
                    || !slot.HasSkill
                    || !slot.IsUnlocked
                    || string.IsNullOrWhiteSpace(slot.SkillId)
                    || ClassSkillBarAndCooldownSystem.IsTacticalOnly(slot))
                {
                    continue;
                }

                string trimmed = slot.SkillId.Trim();
                if (seen.Add(trimmed))
                    OrderedSkillIds.Add(trimmed);
            }
        }

        public void ClearAll()
        {
            OrderedSkillIds.Clear();
        }

        public AutoAttackSkillRotationConfig Clone()
        {
            var copy = new AutoAttackSkillRotationConfig();
            for (int i = 0; i < OrderedSkillIds.Count; i++)
            {
                copy.OrderedSkillIds.Add(OrderedSkillIds[i]);
            }

            return copy;
        }

        public string Serialize()
        {
            if (OrderedSkillIds.Count == 0)
                return string.Empty;

            var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var cleaned = new List<string>(OrderedSkillIds.Count);
            for (int i = 0; i < OrderedSkillIds.Count; i++)
            {
                string id = OrderedSkillIds[i];
                if (string.IsNullOrWhiteSpace(id))
                    continue;

                string trimmed = id.Trim();
                if (seen.Add(trimmed))
                    cleaned.Add(trimmed);
            }

            return cleaned.Count == 0 ? string.Empty : string.Join("|", cleaned);
        }

        public static AutoAttackSkillRotationConfig Deserialize(string raw)
        {
            var config = new AutoAttackSkillRotationConfig();
            if (string.IsNullOrWhiteSpace(raw))
                return config;

            string[] parts = raw.Split('|');
            var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            for (int i = 0; i < parts.Length; i++)
            {
                string part = parts[i];
                if (string.IsNullOrWhiteSpace(part))
                    continue;

                string trimmed = part.Trim();
                if (seen.Add(trimmed))
                    config.OrderedSkillIds.Add(trimmed);
            }

            return config;
        }

        public static string BuildStorageKey(string accountId, string unitId, string classId)
        {
            string acc = SanitizeStorageSegment(accountId);
            string unit = SanitizeStorageSegment(unitId);
            string cls = SanitizeStorageSegment(classId);
            return PrefKeyPrefix + acc + "." + unit + "." + cls;
        }

        private static string SanitizeStorageSegment(string value)
        {
            if (string.IsNullOrWhiteSpace(value))
                return "default";

            string trimmed = value.Trim();
            char[] buffer = new char[trimmed.Length];
            for (int i = 0; i < trimmed.Length; i++)
            {
                char ch = char.ToLowerInvariant(trimmed[i]);
                bool isValid = (ch >= 'a' && ch <= 'z')
                    || (ch >= '0' && ch <= '9')
                    || ch == '_'
                    || ch == '-';
                buffer[i] = isValid ? ch : '_';
            }

            return new string(buffer);
        }
    }

    /// <summary>
    /// Round-robin selector that picks the next ready, unlocked, non-tactical-only
    /// class-bar slot matching an <see cref="AutoAttackSkillRotationConfig"/>.
    /// </summary>
    public static class AutoAttackSkillRotationSelector
    {
        public static int PickNextReadySkillSlotIndex(
            AutoAttackSkillRotationConfig config,
            IList<ClassSkillBarSlotData> barSlots,
            Func<ClassSkillBarSlotData, bool> isReadyToCast,
            ref int roundRobinCursor)
        {
            if (config == null || config.OrderedSkillIds.Count == 0 || barSlots == null || barSlots.Count == 0)
                return -1;

            int count = config.OrderedSkillIds.Count;
            int start = roundRobinCursor % count;
            if (start < 0)
                start += count;
            roundRobinCursor = start;

            for (int offset = 0; offset < count; offset++)
            {
                int idx = (start + offset) % count;
                string skillId = config.OrderedSkillIds[idx];
                if (string.IsNullOrWhiteSpace(skillId))
                    continue;

                int slotIdx = FindMatchingSlotIndex(barSlots, skillId.Trim());
                if (slotIdx < 0)
                    continue;

                ClassSkillBarSlotData slot = barSlots[slotIdx];
                if (isReadyToCast == null || isReadyToCast(slot))
                {
                    roundRobinCursor = (idx + 1) % count;
                    return slotIdx;
                }
            }

            return -1;
        }

        public static int PickNextReadySkillSlotIndex(
            AutoAttackSkillRotationConfig config,
            IList<ClassSkillBarSlotData> barSlots,
            Func<ClassSkillBarSlotData, bool> isReadyToCast)
        {
            int cursor = 0;
            return PickNextReadySkillSlotIndex(config, barSlots, isReadyToCast, ref cursor);
        }

        private static int FindMatchingSlotIndex(IList<ClassSkillBarSlotData> barSlots, string skillId)
        {
            for (int slotIdx = 0; slotIdx < barSlots.Count; slotIdx++)
            {
                ClassSkillBarSlotData slot = barSlots[slotIdx];
                if (slot == null
                    || !slot.HasSkill
                    || !slot.IsUnlocked
                    || ClassSkillBarAndCooldownSystem.IsTacticalOnly(slot))
                {
                    continue;
                }

                if (string.Equals(slot.SkillId, skillId, StringComparison.OrdinalIgnoreCase))
                    return slotIdx;
            }

            return -1;
        }
    }
}
