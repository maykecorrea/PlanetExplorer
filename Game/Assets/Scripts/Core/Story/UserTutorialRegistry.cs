using System;
using System.Collections.Generic;

namespace PlanetDiscover.Core.Story
{
    public enum UserTutorialId
    {
        GameplayIntro = 0,
        SpaceFlight = 1,
        MotherShipPropulsion = 2,
        LevelUpPoints = 3,
        GlobalChat = 4,
        PartnerAi = 5,
        KoorDwarfShop = 6,
        ShipDwarfWorkshop = 7,
        TerraNovaRts = 8
    }

    public interface IUserTutorialStore
    {
        bool HasSeen(string normalizedAccountId, UserTutorialId id);
        void MarkSeen(string normalizedAccountId, UserTutorialId id);
        void ClearOne(string normalizedAccountId, UserTutorialId id);
        void ClearAccount(string normalizedAccountId);
    }

    public sealed class InMemoryUserTutorialStore : IUserTutorialStore
    {
        private readonly object _sync = new object();
        private readonly HashSet<string> _seen = new HashSet<string>(StringComparer.Ordinal);

        public bool HasSeen(string normalizedAccountId, UserTutorialId id)
        {
            string key = BuildKey(normalizedAccountId, id);
            lock (_sync)
            {
                return _seen.Contains(key);
            }
        }

        public void MarkSeen(string normalizedAccountId, UserTutorialId id)
        {
            string key = BuildKey(normalizedAccountId, id);
            lock (_sync)
            {
                _seen.Add(key);
            }
        }

        public void ClearOne(string normalizedAccountId, UserTutorialId id)
        {
            string key = BuildKey(normalizedAccountId, id);
            lock (_sync)
            {
                _seen.Remove(key);
            }
        }

        public void ClearAccount(string normalizedAccountId)
        {
            string prefix = (normalizedAccountId ?? string.Empty) + "|";
            lock (_sync)
            {
                _seen.RemoveWhere(entry => entry.StartsWith(prefix, StringComparison.Ordinal));
            }
        }

        private static string BuildKey(string normalizedAccountId, UserTutorialId id)
        {
            return (normalizedAccountId ?? string.Empty) + "|" + ((int)id);
        }
    }

    public static class UserTutorialRegistry
    {
        public const string DefaultAccountId = "DEFAULT_ACC";
        public const string PrefsKeyPrefix = "PD_UserTutorialSeen_v1_";

        public static readonly UserTutorialId[] AllIds = new[]
        {
            UserTutorialId.GameplayIntro,
            UserTutorialId.SpaceFlight,
            UserTutorialId.MotherShipPropulsion,
            UserTutorialId.LevelUpPoints,
            UserTutorialId.GlobalChat,
            UserTutorialId.PartnerAi,
            UserTutorialId.KoorDwarfShop,
            UserTutorialId.ShipDwarfWorkshop,
            UserTutorialId.TerraNovaRts
        };

        public static IUserTutorialStore Store { get; private set; } = new InMemoryUserTutorialStore();

        public static string ActiveAccountId { get; private set; } = DefaultAccountId;

        public static string NormalizeAccountId(string accountId)
        {
            if (string.IsNullOrWhiteSpace(accountId))
                return "default_acc";

            string trimmed = accountId.Trim().ToLowerInvariant();
            char[] chars = new char[trimmed.Length];
            for (int i = 0; i < trimmed.Length; i++)
            {
                char c = trimmed[i];
                bool isValid = (c >= 'a' && c <= 'z')
                    || (c >= '0' && c <= '9')
                    || c == '_'
                    || c == '-';
                chars[i] = isValid ? c : '_';
            }

            return new string(chars);
        }

        public static string GetTutorialKey(UserTutorialId id)
        {
            switch (id)
            {
                case UserTutorialId.GameplayIntro:
                    return "gameplay_intro";
                case UserTutorialId.SpaceFlight:
                    return "space_flight";
                case UserTutorialId.MotherShipPropulsion:
                    return "mothership_propulsion";
                case UserTutorialId.LevelUpPoints:
                    return "levelup_points";
                case UserTutorialId.GlobalChat:
                    return "global_chat";
                case UserTutorialId.PartnerAi:
                    return "partner_ai";
                case UserTutorialId.KoorDwarfShop:
                    return "koor_dwarf_shop";
                case UserTutorialId.ShipDwarfWorkshop:
                    return "ship_dwarf_workshop";
                case UserTutorialId.TerraNovaRts:
                    return "terra_nova_rts";
                default:
                    return id.ToString().ToLowerInvariant();
            }
        }

        public static string BuildPrefKey(string accountId, UserTutorialId id)
        {
            return PrefsKeyPrefix + NormalizeAccountId(accountId) + "_" + GetTutorialKey(id);
        }

        public static void UseStore(IUserTutorialStore store)
        {
            Store = store ?? new InMemoryUserTutorialStore();
        }

        public static void SetActiveAccount(string accountId)
        {
            ActiveAccountId = string.IsNullOrWhiteSpace(accountId) ? DefaultAccountId : accountId.Trim();
        }

        public static bool HasSeen(UserTutorialId id, string accountId = null)
        {
            string normalized = NormalizeAccountId(accountId ?? ActiveAccountId);
            return Store.HasSeen(normalized, id);
        }

        public static void MarkSeen(UserTutorialId id, string accountId = null)
        {
            string normalized = NormalizeAccountId(accountId ?? ActiveAccountId);
            Store.MarkSeen(normalized, id);
        }

        public static void ClearOneForTests(UserTutorialId id, string accountId = null)
        {
            string normalized = NormalizeAccountId(accountId ?? ActiveAccountId);
            Store.ClearOne(normalized, id);
        }

        public static void ClearAccountForTests(string accountId = null)
        {
            string normalized = NormalizeAccountId(accountId ?? ActiveAccountId);
            Store.ClearAccount(normalized);
        }

        public static void ResetForTests()
        {
            ActiveAccountId = DefaultAccountId;
            Store = new InMemoryUserTutorialStore();
        }
    }
}
