using PlanetDiscover.Core.Story;
using UnityEngine;

namespace PlanetDiscover.Presentation.UI
{
    public sealed class PlayerPrefsUserTutorialStore : IUserTutorialStore
    {
        private const string LegacyMigratedSuffix = "_migrated_v1";

        public static bool TryGetLegacyGlobalKey(UserTutorialId id, out string legacyKey)
        {
            switch (id)
            {
                case UserTutorialId.SpaceFlight:
                    legacyKey = "PD_Set_SpaceFlightTutorialSeen_v2";
                    return true;
                case UserTutorialId.MotherShipPropulsion:
                    legacyKey = "PD_HasSeenMotherShipPropulsionTutorial";
                    return true;
                case UserTutorialId.LevelUpPoints:
                    legacyKey = "pd_levelup_points_tutorial_seen_v1";
                    return true;
                case UserTutorialId.GlobalChat:
                    legacyKey = "pd_chat_tutorial_seen_v1";
                    return true;
                default:
                    legacyKey = null;
                    return false;
            }
        }

        public bool HasSeen(string normalizedAccountId, UserTutorialId id)
        {
            string key = UserTutorialRegistry.BuildPrefKey(normalizedAccountId, id);
            if (PlayerPrefs.GetInt(key, 0) != 0)
                return true;

            if (TryGetLegacyGlobalKey(id, out string legacyKey)
                && PlayerPrefs.GetInt(legacyKey, 0) != 0
                && PlayerPrefs.GetInt(legacyKey + LegacyMigratedSuffix, 0) == 0)
            {
                PlayerPrefs.SetInt(key, 1);
                PlayerPrefs.SetInt(legacyKey + LegacyMigratedSuffix, 1);
                PlayerPrefs.Save();
                return true;
            }

            return false;
        }

        public void MarkSeen(string normalizedAccountId, UserTutorialId id)
        {
            PlayerPrefs.SetInt(UserTutorialRegistry.BuildPrefKey(normalizedAccountId, id), 1);
            PlayerPrefs.Save();
        }

        public void ClearOne(string normalizedAccountId, UserTutorialId id)
        {
            PlayerPrefs.DeleteKey(UserTutorialRegistry.BuildPrefKey(normalizedAccountId, id));
            if (TryGetLegacyGlobalKey(id, out string legacyKey))
            {
                PlayerPrefs.DeleteKey(legacyKey);
                PlayerPrefs.DeleteKey(legacyKey + LegacyMigratedSuffix);
            }
            PlayerPrefs.Save();
        }

        public void ClearAccount(string normalizedAccountId)
        {
            var allIds = UserTutorialRegistry.AllIds;
            for (int i = 0; i < allIds.Length; i++)
            {
                ClearOne(normalizedAccountId, allIds[i]);
            }
        }
    }

    public static class UserTutorialPersistence
    {
        private static bool _installed;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void InstallBeforeSceneLoad()
        {
            EnsureInstalled();
        }

        public static void EnsureInstalled()
        {
            if (_installed && UserTutorialRegistry.Store is PlayerPrefsUserTutorialStore)
                return;
            UserTutorialRegistry.UseStore(new PlayerPrefsUserTutorialStore());
            _installed = true;
        }

        public static void SetActiveAccount(string accountId)
        {
            EnsureInstalled();
            UserTutorialRegistry.SetActiveAccount(accountId);
        }

        public static bool HasSeen(UserTutorialId id, string accountId = null)
        {
            EnsureInstalled();
            return UserTutorialRegistry.HasSeen(id, accountId);
        }

        public static void MarkSeen(UserTutorialId id, string accountId = null)
        {
            EnsureInstalled();
            UserTutorialRegistry.MarkSeen(id, accountId);
        }

        public static void ClearOneForTests(UserTutorialId id, string accountId = null)
        {
            EnsureInstalled();
            UserTutorialRegistry.ClearOneForTests(id, accountId);
        }

        public static void ClearAccountForTests(string accountId = null)
        {
            EnsureInstalled();
            UserTutorialRegistry.ClearAccountForTests(accountId);
        }
    }
}
