using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using PlanetDiscover.Core.Base;
using PlanetDiscover.Core.Characters;
using PlanetDiscover.Core.Combat;
using PlanetDiscover.Core.Cosmos;
using PlanetDiscover.Core.Farming;
using PlanetDiscover.Core.Items;
using PlanetDiscover.Core.Monsters;
using PlanetDiscover.Core.PvP;
using PlanetDiscover.Core.Quests;
using PlanetDiscover.Core.Security;
using PlanetDiscover.Core.Story;
using PlanetDiscover.Core.TimeEvents;
using PlanetDiscover.Core.World;
using UnityEngine;

namespace PlanetDiscover.Backend
{
    public interface IGameRepository
    {
        bool Save(GameSession session, string slotName = "save_slot_1");
        bool Load(GameSession session, string slotName = "save_slot_1");
        bool Exists(string slotName = "save_slot_1");
    }

    [Serializable]
    public class SerializedChunkDto
    {
        public string ChunkKey;
        public TerrainCell3D[] Cells;
    }

    [Serializable]
    public class SerializedPlanetGridDto
    {
        public string PlanetId;
        public List<SerializedChunkDto> ModifiedChunks = new List<SerializedChunkDto>();
    }

    [Serializable]
    public class PhaseEnigmaSolvedFlagDto
    {
        public string EnigmaId;
        public bool Solved;
    }

    [Serializable]
    public class SaveSlotSummary
    {
        public int SlotIndex;       // 1..4 (0 para auto-checkpoints)
        public string SlotName;     // save_slot_1 .. save_slot_4 | cp_<campaignId> | boss_autocheckpoint
        public bool Exists;
        public string CampaignId;
        public string AccountId;
        public string ActiveSceneName;
        public string HeroName;
        public string HeroClassId;
        public int HeroLevel;
        public string LocationLabel;
        public string SavedAtIso;
        public bool KorrLoyaltyEarned;
        public bool KorrCityAbandoned;
        public string HeroUnitId;
        public string HeroPortraitId;
        public string AvatarBodyPresetId;
        public bool HeroIsFemale;
        public int SquadCount;
        public int Gold;
        public int CosmicDay;
        public int SaveFormatVersion;
    }

    [Serializable]
    public class SpaceFlightSaveSnapshot
    {
        public string OrbitPlanetId;
        public float PosX;
        public float PosY;
        public float PosZ;
        public float VelX;
        public float VelY;
        public float VelZ;
        public float RotX;
        public float RotY;
        public float RotZ;
        public float RotW = 1f;
        public float CruiseThrottleRatio;
        public float SpeedLimiterRatio = 1f;
        public int PropulsionProfile;
        public bool FlightAssistEnabled = true;
        public float WarpFuel;
        public float BoostEnergy = 1f;
        public float HullHp;
        public float ShieldHp;
        public float AttackEnergy;

        public SpaceFlightSaveSnapshot Clone()
        {
            return (SpaceFlightSaveSnapshot)MemberwiseClone();
        }
    }

    [Serializable]
    public class GameSaveSnapshot
    {
        public int Version = 8;
        public string CampaignId;
        public string AccountId;
        public int ActiveSaveSlot;
        public string ActiveSceneName;
        public string SavedAtIso;
        public string LocationLabel;
        public int Stamina;
        public TileCoord HeroMapTile;
        public float HeroWorldX;
        public float HeroWorldZ;
        public float HeroYawDegrees;
        public bool HasExactWorldPos;
        public int ActiveMotherShipDeck;
        public bool HasActiveMotherShipDeck;
        public GalacticClock Clock;
        public InventorySystem Inventory;
        public LivestockSystem Livestock;
        public BaseUpgradeManager Upgrades;
        public bool HasBaseUpgradeState;
        public BaseUpgradeSnapshot BaseUpgradeState;
        public ResourceMineSystem ResourceMine;
        public BarracksAndFleetSystem BarracksAndFleet;
        public HangarFleetManager Hangar;
        public MedicalBackpackState MedicalBackpack;
        public StarGalaxySystem Galaxy;
        public TradeDiplomacyEngine Trade;
        public StoryProgressState Story;
        public MainStoryChroniclesState MainStory;
        public SideQuestProgressState SideQuests;
        public DailyMissionBoardState DailyMissions;
        public BestiaryDiscoveryState Bestiary;
        public TreasureChestProgressState TreasureChests;
        public KoorDwarfMerchantSystem KoorDwarfMerchant;
        public List<NpcMerchantShop> CustomNpcShops = new List<NpcMerchantShop>();
        public KharDunCenarioCBossDilemmaState CenarioCBossDilemma;
        public Chapter01TrilogyProgressState Chapter01Trilogy;
        public string VaelMoraProgressSerialized;
        public string FerrumIXProgressSerialized;
        public string NoZeroProgressSerialized;
        public string MiragemProgressSerialized;
        public string SelvaVyrProgressSerialized;
        public string FendaDestrocosProgressSerialized;
        public string EclipsePerpetuoProgressSerialized;
        public string MarDeNevoaProgressSerialized;
        public string CoracaoAnuProgressSerialized;
        public string PlanetaryQuestsProgressSerialized;
        public PlayerJourneyProgressState Journey;
        public AvatarCustomizationData Avatar;
        public WeaponEnchantProgressState WeaponEnchants;
        public PlanetConquestManager PlanetConquest;
        public CosmicStoryCampaignProgressState CosmicStory;
        public int CrystalDust;
        public PvPRankingProfile PvPProfile;
        public List<CombatUnitState> Squad = new List<CombatUnitState>();
        public List<CombatUnitState> ReserveSquad = new List<CombatUnitState>();
        public List<PartyVitalSnapshot> PartyVitalsAtSave = new List<PartyVitalSnapshot>();
        public string LastCheckpointSocketName;
        public List<string> AutoSavedFirstEntryPlanets = new List<string>();
        public ActiveSpecialEvent ActiveEvent;
        public bool HasActiveEvent;
        public List<SerializedPlanetGridDto> PlanetGrids = new List<SerializedPlanetGridDto>();
        public List<string> ColonizedExplorationPlanetIds = new List<string>();
        public List<string> CompletedAureaNexoContractIds = new List<string>();
        public int CosmicMapMinigamePiecesCollected;
        public bool SecretPlanetAetherUnlocked;
        public List<string> SecretPlanetClaimedRelics = new List<string>();
        public List<string> SecretPlanetDefeatedGuardians = new List<string>();
        public List<string> DefeatedArchonGeneralIds = new List<string>();
        public List<string> BossBuffWarningShownIds = new List<string>();
        public List<string> CompletedNpcFirstConversationIds = new List<string>();
        public bool ArchonBaseVisited;
        public List<string> StarMapSecretDiscoveries = new List<string>();
        public string PreferredWavePreset = "Balanced";
        public List<PhaseEnigmaSolvedFlagDto> PhaseEnigmaSolvedFlags = new List<PhaseEnigmaSolvedFlagDto>();
        public SpaceBountyBoardState SpaceBounties;
        public HabitatDiscoveryProgress HabitatDiscovery;
        public bool HasAutoSavedSpaceEntry;
        public bool HasSavedGameMode;
        public int SavedGameMode;
        public bool HasSavedIsInsideMotherShip;
        public bool SavedIsInsideMotherShip;
        public bool HasSpaceFlightState;
        public SpaceFlightSaveSnapshot SpaceFlightState;
        public string PendingCosmicStoryActId;
    }

    /// <summary>
    /// Repositório local em JSON compatível com Desktop e WebGL (Application.persistentDataPath).
    /// </summary>
    public class LocalJsonSaveRepository : IGameRepository
    {
        public const int TotalManualSaveSlots = 4;
        public const string BossAutoCheckpointSlotName = "boss_autocheckpoint";

        private readonly string _baseDirectory;

        /// <summary>
        /// Disparado depois que QUALQUER repositório grava um slot (pasta, slot, conteúdo bruto).
        /// Estático porque cenas diferentes criam instâncias novas para a mesma pasta do jogador.
        /// </summary>
        public static event Action<string, string, string> AnySlotWritten;
        /// <summary>Disparado depois que QUALQUER repositório apaga um slot (pasta, slot).</summary>
        public static event Action<string, string> AnySlotDeleted;

        public LocalJsonSaveRepository(string customDirectory = null)
        {
            _baseDirectory = string.IsNullOrEmpty(customDirectory) ? Application.persistentDataPath : customDirectory;
        }

        public string BaseDirectory => _baseDirectory;

        public string GetSlotFilePath(string slotName) => GetPath(slotName);

        /// <summary>Conteúdo bruto (ENC1:/CHK1:/JSON) do slot, ou null se não existir.</summary>
        public string ReadRawSlot(string slotName)
        {
            string path = GetPath(slotName);
            return File.Exists(path) ? File.ReadAllText(path) : null;
        }

        /// <summary>Grava conteúdo bruto vindo da nuvem SEM disparar SlotWritten (evita eco de upload).</summary>
        public void WriteRawSlotFromCloud(string slotName, string rawContent)
        {
            if (string.IsNullOrEmpty(slotName) || rawContent == null) return;
            WriteFileAtomically(GetPath(slotName), rawContent);
        }

        private static void WriteFileAtomically(string path, string content)
        {
            string dir = Path.GetDirectoryName(path);
            if (!string.IsNullOrEmpty(dir))
                Directory.CreateDirectory(dir);
            string tmp = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
            try
            {
                File.WriteAllText(tmp, content);
                if (File.Exists(path))
                {
                    try
                    {
                        File.Replace(tmp, path, destinationBackupFileName: null, ignoreMetadataErrors: true);
                    }
                    catch (PlatformNotSupportedException)
                    {
                        ReplaceViaMoveFallback(tmp, path);
                    }
                    catch (IOException)
                    {
                        ReplaceViaMoveFallback(tmp, path);
                    }
                }
                else
                {
                    File.Move(tmp, path);
                }
            }
            finally
            {
                if (File.Exists(tmp))
                {
                    try { File.Delete(tmp); } catch { /* ignore cleanup failure */ }
                }
            }
        }

        private static void ReplaceViaMoveFallback(string tmp, string path)
        {
#if NETSTANDARD2_1_OR_GREATER || NETCOREAPP3_0_OR_GREATER
            File.Move(tmp, path, overwrite: true);
#else
            if (File.Exists(path)) File.Delete(path);
            File.Move(tmp, path);
#endif
        }

        /// <summary>Apaga o slot local SEM disparar SlotDeleted (apagado em outro PC).</summary>
        public void DeleteRawSlotFromCloud(string slotName)
        {
            string path = GetPath(slotName);
            if (File.Exists(path)) File.Delete(path);
        }

        private void RaiseSlotWritten(string slotName, string rawContent)
        {
            try { AnySlotWritten?.Invoke(_baseDirectory, slotName, rawContent); }
            catch (Exception ex) { Debug.LogWarning("[SaveSync] " + ex.GetType().Name + ": " + ex.Message); }
        }

        public static string GetManualSlotName(int slotIndex)
        {
            if (slotIndex < 1 || slotIndex > TotalManualSaveSlots)
                throw new ArgumentOutOfRangeException(nameof(slotIndex), $"Slot de save deve estar entre 1 e {TotalManualSaveSlots}.");
            return $"save_slot_{slotIndex}";
        }

        public static string SanitizeCampaignId(string raw)
        {
            if (string.IsNullOrWhiteSpace(raw)) return string.Empty;
            var sb = new System.Text.StringBuilder(raw.Length);
            for (int i = 0; i < raw.Length && sb.Length < 40; i++)
            {
                char c = char.ToLowerInvariant(raw[i]);
                if ((c >= 'a' && c <= 'z') || (c >= '0' && c <= '9') || c == '_' || c == '-')
                    sb.Append(c);
            }
            return sb.ToString();
        }

        /// <summary>
        /// Nome do slot dedicado de auto-checkpoint isolado por campanha (<c>cp_&lt;campaignId&gt;</c>),
        /// compatível com <see cref="VpsSaveSync"/> e com a VPS (<c>/api/account/saves/:slot</c>),
        /// garantindo que uma campanha NUNCA puxe nem sobrescreva o checkpoint de outro jogo!
        /// </summary>
        public static string GetCampaignCheckpointSlotName(string campaignId)
        {
            string clean = SanitizeCampaignId(campaignId);
            if (string.IsNullOrEmpty(clean)) return "checkpoint_slot_1";
            if (clean.Length > 24) clean = clean.Substring(0, 24);
            return "cp_" + clean;
        }

        private string GetPath(string slotName) => Path.Combine(_baseDirectory, $"{slotName}.json");

        public bool Exists(string slotName = "save_slot_1") => File.Exists(GetPath(slotName));

        public bool SaveToSlot(GameSession session, int slotIndex, string locationLabel = null)
        {
            if (session != null && !string.IsNullOrWhiteSpace(locationLabel))
                session.CurrentSaveLocationLabel = locationLabel;
            return Save(session, GetManualSlotName(slotIndex));
        }

        public bool LoadFromSlot(GameSession session, int slotIndex)
        {
            return Load(session, GetManualSlotName(slotIndex));
        }

        public bool DeleteSlot(int slotIndex)
        {
            string slotName = GetManualSlotName(slotIndex);
            return DeleteNamedSlot(slotName);
        }

        public bool DeleteNamedSlot(string slotName)
        {
            if (string.IsNullOrWhiteSpace(slotName)) return false;
            string path = GetPath(slotName);
            if (!File.Exists(path)) return false;
            File.Delete(path);
            try { AnySlotDeleted?.Invoke(_baseDirectory, slotName); }
            catch (Exception ex) { Debug.LogWarning("[SaveSync] " + ex.GetType().Name + ": " + ex.Message); }
            return true;
        }

        /// <summary>Retorna o primeiro slot manual (1..4) vazio, ou 0 se todos os 4 estiverem ocupados.</summary>
        public int FindFirstEmptyManualSlot()
        {
            for (int i = 1; i <= TotalManualSaveSlots; i++)
            {
                if (!Exists(GetManualSlotName(i)))
                    return i;
            }
            return 0;
        }

        /// <summary>Retorna o slot manual (1..4) pertencente à campanha informada, ou 0 se nenhum corresponder.</summary>
        public int FindManualSlotForCampaign(string campaignId, string accountIdHint = null)
        {
            string clean = SanitizeCampaignId(campaignId);
            if (string.IsNullOrEmpty(clean)) return 0;
            var summaries = GetAllSlotSummaries(accountIdHint);
            for (int i = 0; i < summaries.Length; i++)
            {
                if (summaries[i] != null && summaries[i].Exists &&
                    string.Equals(SanitizeCampaignId(summaries[i].CampaignId), clean, StringComparison.OrdinalIgnoreCase))
                {
                    return summaries[i].SlotIndex;
                }
            }
            return 0;
        }

        /// <summary>
        /// Retorna o slot manual (1..4) mais recentemente salvo pertencente à campanha informada (último save spot do jogador),
        /// ou 0 se nenhum slot pertencer a essa campanha.
        /// </summary>
        public int FindMostRecentManualSlotForCampaign(string campaignId, string accountIdHint = null)
        {
            string clean = SanitizeCampaignId(campaignId);
            if (string.IsNullOrEmpty(clean)) return 0;
            var summaries = GetAllSlotSummaries(accountIdHint);
            int bestSlot = 0;
            string bestIso = "";
            for (int i = 0; i < summaries.Length; i++)
            {
                var s = summaries[i];
                if (s == null || !s.Exists) continue;
                if (!string.Equals(SanitizeCampaignId(s.CampaignId), clean, StringComparison.OrdinalIgnoreCase))
                    continue;
                string iso = s.SavedAtIso ?? "";
                if (bestSlot == 0 || CompareSavedTimestamps(iso, bestIso) > 0)
                {
                    bestSlot = s.SlotIndex;
                    bestIso = iso;
                }
            }
            return bestSlot;
        }

        /// <summary>
        /// Verifica se um slot manual pertence à campanha atual (ou está vazio), impedindo que um auto-checkpoint
        /// sobrescreva o save de outra campanha!
        /// </summary>
        public bool IsManualSlotOwnedByOrEmpty(int slotIndex, string campaignId, string accountIdHint = null)
        {
            if (slotIndex < 1 || slotIndex > TotalManualSaveSlots) return false;
            string slotName = GetManualSlotName(slotIndex);
            if (!Exists(slotName)) return true;
            if (!TryReadSlotMetadata(slotName, out var meta, accountIdHint)) return false;
            string cleanExpected = SanitizeCampaignId(campaignId);
            string cleanSlot = SanitizeCampaignId(meta.CampaignId);
            return !string.IsNullOrEmpty(cleanExpected)
                && !string.IsNullOrEmpty(cleanSlot)
                && string.Equals(cleanExpected, cleanSlot, StringComparison.OrdinalIgnoreCase);
        }

        public bool TryLoadManualSlotIfMatchesCampaign(GameSession session, int slotIndex, string expectedCampaignId)
        {
            if (session == null || slotIndex < 1 || slotIndex > TotalManualSaveSlots) return false;
            string slotName = GetManualSlotName(slotIndex);
            if (!Exists(slotName)) return false;
            if (!TryReadSlotMetadata(slotName, out var meta, session.ActiveAccountId)) return false;
            string cleanExpected = SanitizeCampaignId(expectedCampaignId);
            string cleanFound = SanitizeCampaignId(meta.CampaignId);
            if (!string.IsNullOrEmpty(cleanExpected) && !string.IsNullOrEmpty(cleanFound)
                && !string.Equals(cleanExpected, cleanFound, StringComparison.OrdinalIgnoreCase))
            {
                return false;
            }
            return Load(session, slotName);
        }

        public bool SaveCampaignAutoCheckpoint(GameSession session, string locationLabel = null)
        {
            if (session == null) return false;
            if (!string.IsNullOrWhiteSpace(locationLabel))
                session.CurrentSaveLocationLabel = locationLabel;
            string slotName = GetCampaignCheckpointSlotName(session.EnsureCampaignId());
            return Save(session, slotName);
        }

        public bool TryLoadCampaignAutoCheckpoint(GameSession session)
        {
            if (session == null || string.IsNullOrWhiteSpace(session.CampaignId)) return false;
            string slotName = GetCampaignCheckpointSlotName(session.CampaignId);
            if (!Exists(slotName)) return false;
            if (!TryReadSlotMetadata(slotName, out var meta, session.ActiveAccountId)) return false;
            string cleanExpected = SanitizeCampaignId(session.CampaignId);
            string cleanFound = SanitizeCampaignId(meta.CampaignId);
            if (string.IsNullOrEmpty(cleanExpected)
                || string.IsNullOrEmpty(cleanFound)
                || !string.Equals(cleanExpected, cleanFound, StringComparison.OrdinalIgnoreCase))
                return false;
            return Load(session, slotName);
        }

        public bool SaveBossEntryAutoCheckpoint(GameSession session, string locationLabel = "Khar-Dûn · Entrada do BOSS (Colosso Subterrâneo)")
        {
            if (session != null && !string.IsNullOrWhiteSpace(locationLabel))
                session.CurrentSaveLocationLabel = locationLabel;
            return Save(session, BossAutoCheckpointSlotName);
        }

        public bool LoadBossEntryAutoCheckpoint(GameSession session)
        {
            return Load(session, BossAutoCheckpointSlotName);
        }

        public bool HasBossEntryAutoCheckpoint() => Exists(BossAutoCheckpointSlotName);

        /// <summary>
        /// Verifica se existe <c>boss_autocheckpoint.json</c> pertencente EXCLUSIVAMENTE à campanha informada,
        /// impedindo que um novo jogo ou outra campanha puxe o checkpoint do Colosso de outro save!
        /// </summary>
        public bool HasBossEntryAutoCheckpointForCampaign(string expectedCampaignId, bool allowLegacyUnbound = false, string accountIdHint = null)
        {
            if (!Exists(BossAutoCheckpointSlotName)) return false;
            if (!TryReadSlotMetadata(BossAutoCheckpointSlotName, out var meta, accountIdHint)) return false;
            string cleanExpected = SanitizeCampaignId(expectedCampaignId);
            string cleanFound = SanitizeCampaignId(meta.CampaignId);
            if (string.IsNullOrEmpty(cleanFound))
                return allowLegacyUnbound;
            return !string.IsNullOrEmpty(cleanExpected)
                && string.Equals(cleanExpected, cleanFound, StringComparison.OrdinalIgnoreCase);
        }

        public bool TryLoadBossEntryAutoCheckpointForCampaign(GameSession session, string expectedCampaignId, bool allowLegacyUnbound = false)
        {
            if (session == null) return false;
            if (!HasBossEntryAutoCheckpointForCampaign(expectedCampaignId, allowLegacyUnbound, session.ActiveAccountId))
                return false;
            return Load(session, BossAutoCheckpointSlotName);
        }

        public bool TryReadSlotMetadata(string slotName, out SaveSlotSummary summary, string accountIdHint = null)
        {
            summary = new SaveSlotSummary
            {
                SlotIndex = ParseManualSlotIndex(slotName),
                SlotName = slotName ?? "",
                Exists = false,
                HeroName = "Slot Vazio",
                HeroLevel = 0,
                LocationLabel = "—",
                SavedAtIso = ""
            };

            if (string.IsNullOrWhiteSpace(slotName)) return false;
            string path = GetPath(slotName);
            if (!File.Exists(path)) return false;

            try
            {
                string raw = File.ReadAllText(path);
                if (string.IsNullOrWhiteSpace(raw)) return false;
                string json = ExtractPlainJsonFromRaw(raw, slotName, accountIdHint);
                if (string.IsNullOrEmpty(json)) return false;

                var snap = JsonUtility.FromJson<GameSaveSnapshot>(json);
                if (snap == null) return false;

                PopulateSummaryFromSnapshot(summary, snap);
                return summary.Exists;
            }
            catch
            {
                return false;
            }
        }

        public static bool IsManualSlotName(string slotName, out int slotIndex)
        {
            slotIndex = 0;
            if (string.IsNullOrEmpty(slotName) || !slotName.StartsWith("save_slot_", StringComparison.OrdinalIgnoreCase))
                return false;
            string suffix = slotName.Substring("save_slot_".Length);
            if (!int.TryParse(suffix, NumberStyles.None, CultureInfo.InvariantCulture, out int idx))
                return false;
            if (idx < 1 || idx > TotalManualSaveSlots)
                return false;
            if (!string.Equals(suffix, idx.ToString(CultureInfo.InvariantCulture), StringComparison.Ordinal))
                return false;
            slotIndex = idx;
            return true;
        }

        private static bool TryParseAnyManualSlotIndex(string slotName, out int slotIndex)
        {
            slotIndex = 0;
            if (string.IsNullOrEmpty(slotName) || !slotName.StartsWith("save_slot_", StringComparison.OrdinalIgnoreCase))
                return false;
            string suffix = slotName.Substring("save_slot_".Length);
            if (!int.TryParse(suffix, NumberStyles.None, CultureInfo.InvariantCulture, out int idx))
                return false;
            if (idx < 1 || idx > 9)
                return false;
            if (!string.Equals(suffix, idx.ToString(CultureInfo.InvariantCulture), StringComparison.Ordinal))
                return false;
            slotIndex = idx;
            return true;
        }

        private static int ParseManualSlotIndex(string slotName)
        {
            return IsManualSlotName(slotName, out int idx) ? idx : 0;
        }

        private static string ExtractPlainJsonFromRaw(string raw, string slotName, string accountIdHint)
        {
            if (string.IsNullOrWhiteSpace(raw)) return null;
            if (raw.StartsWith("ENC1:", StringComparison.Ordinal))
            {
                return CryptoVault.VerifyAndDecryptPayload(raw.Substring(5), out string plain, slotName) ? plain : null;
            }
            if (raw.StartsWith("CHK1:", StringComparison.Ordinal))
            {
                string trimmedEnv = raw.Substring(5).Trim();
                string primaryAcc = string.IsNullOrWhiteSpace(accountIdHint) ? "DEFAULT_ACC" : accountIdHint.Trim();
                if (CryptoVault.VerifyAndDecryptPayload(trimmedEnv, out string unwrapped, primaryAcc) && !string.IsNullOrEmpty(unwrapped))
                {
                    string[] parts = unwrapped.Split(new[] { '|' }, 4);
                    return parts.Length == 4 ? parts[3] : null;
                }
                if (string.IsNullOrWhiteSpace(accountIdHint) && VpsAccountBackend.ActiveBackend != null)
                {
                    string activeAcc = VpsAccountBackend.ActiveBackend.ActiveRemoteAccountId;
                    if (!string.IsNullOrWhiteSpace(activeAcc)
                        && !string.Equals(activeAcc.Trim(), primaryAcc, StringComparison.Ordinal)
                        && CryptoVault.VerifyAndDecryptPayload(trimmedEnv, out string activeUnwrapped, activeAcc.Trim())
                        && !string.IsNullOrEmpty(activeUnwrapped))
                    {
                        string[] parts = activeUnwrapped.Split(new[] { '|' }, 4);
                        return parts.Length == 4 ? parts[3] : null;
                    }
                }
                return null;
            }
            return raw;
        }

        private static bool TryParseSavedAtUtc(string iso, out DateTime utc)
        {
            utc = DateTime.MinValue;
            if (string.IsNullOrWhiteSpace(iso)) return false;
            return DateTime.TryParse(
                iso.Trim(),
                CultureInfo.InvariantCulture,
                DateTimeStyles.AdjustToUniversal | DateTimeStyles.AssumeUniversal,
                out utc);
        }

        private static int CompareSavedTimestamps(string isoA, string isoB)
        {
            bool okA = TryParseSavedAtUtc(isoA, out DateTime dtA);
            bool okB = TryParseSavedAtUtc(isoB, out DateTime dtB);
            if (okA && okB) return dtA.CompareTo(dtB);
            return string.CompareOrdinal(isoA ?? "", isoB ?? "");
        }

        private static void PopulateSummaryFromSnapshot(SaveSlotSummary summary, GameSaveSnapshot snap)
        {
            summary.Exists = true;
            summary.SaveFormatVersion = snap.Version;
            summary.CampaignId = snap.CampaignId ?? "";
            summary.AccountId = snap.AccountId ?? "";
            summary.ActiveSceneName = snap.ActiveSceneName ?? "";
            summary.SavedAtIso = snap.SavedAtIso ?? "";
            summary.LocationLabel = string.IsNullOrWhiteSpace(snap.LocationLabel) ? "Khar-Dûn" : snap.LocationLabel;

            if (snap.Squad != null && snap.Squad.Count > 0 && snap.Squad[0] != null)
            {
                summary.HeroName = snap.Squad[0].Name;
                summary.HeroLevel = snap.Squad[0].Level;
                summary.HeroUnitId = snap.Squad[0].UnitId ?? "";
                summary.HeroClassId = snap.Squad[0].ArcanaClassId ?? "";
                summary.SquadCount = snap.Squad.Count;
                if (string.Equals(snap.Squad[0].UnitId, PlanetDiscover.Core.Characters.AvatarCustomizationData.AvatarLeaderUnitId, StringComparison.OrdinalIgnoreCase)
                    && !string.IsNullOrWhiteSpace(snap.Squad[0].BodyPresetId))
                {
                    summary.AvatarBodyPresetId = snap.Squad[0].BodyPresetId;
                }
            }

            if (snap.Journey != null)
            {
                summary.HeroPortraitId = snap.Journey.HeroPortraitId ?? "";
                summary.HeroIsFemale = snap.Journey.HeroIsFemale;
                if (string.IsNullOrWhiteSpace(summary.HeroName) && !string.IsNullOrWhiteSpace(snap.Journey.HeroName))
                    summary.HeroName = snap.Journey.HeroName;
            }

            if (snap.Avatar != null && snap.Avatar.IsConfigured && !string.IsNullOrWhiteSpace(snap.Avatar.BodyPresetId))
            {
                summary.AvatarBodyPresetId = snap.Avatar.BodyPresetId;
                summary.HeroIsFemale = snap.Avatar.IsFemale;
                if (string.IsNullOrWhiteSpace(summary.HeroClassId))
                    summary.HeroClassId = snap.Avatar.ArcanaClassId ?? "";

                bool leaderIsAvatar = string.IsNullOrWhiteSpace(summary.HeroUnitId)
                    || string.Equals(summary.HeroUnitId, PlanetDiscover.Core.Characters.AvatarCustomizationData.AvatarLeaderUnitId, StringComparison.OrdinalIgnoreCase);
                if (leaderIsAvatar)
                {
                    summary.HeroPortraitId = CharacterPortraitCatalog.AvatarPortraitIdForPreset(snap.Avatar.BodyPresetId, snap.Avatar.IsFemale);
                    // Garante nome coerente com o Avatar escolhido (evita retrato de avatar customizado exibindo "Aelira"/"Kael" legado)
                    if (!string.IsNullOrWhiteSpace(snap.Avatar.DisplayName))
                        summary.HeroName = snap.Avatar.DisplayName;
                }
            }

            if (snap.Inventory != null)
                summary.Gold = snap.Inventory.Gold;
            if (snap.Clock != null)
                summary.CosmicDay = snap.Clock.Day;
            if (snap.CenarioCBossDilemma != null)
            {
                summary.KorrLoyaltyEarned = snap.CenarioCBossDilemma.KorrLoyaltyEarned;
                summary.KorrCityAbandoned = snap.CenarioCBossDilemma.KorrCityAbandoned;
            }
        }

        public SaveSlotSummary[] GetAllSlotSummaries(string accountIdHint = null)
        {
            var result = new SaveSlotSummary[TotalManualSaveSlots];
            for (int i = 1; i <= TotalManualSaveSlots; i++)
            {
                string slotName = GetManualSlotName(i);
                TryReadSlotMetadata(slotName, out var summary, accountIdHint);
                summary.SlotIndex = i;
                summary.SlotName = slotName;
                result[i - 1] = summary;
            }
            return result;
        }

        private struct SavedGameEntry
        {
            public SaveSlotSummary Summary;
            public DateTime WriteUtc;
            public string CleanCampaignId;
            public bool HasParsedDate;
            public DateTime ParsedUtc;
        }

        /// <summary>
        /// Lista todos os jogos salvos válidos no diretório do jogador (slots manuais save_slot_1..4,
        /// eventuais save_slot_5..9 em disco, cp_*.json, checkpoint_slot_*.json e boss_autocheckpoint.json),
        /// aplicando deduplicação apenas para auto-checkpoints do mesmo disparo de um slot manual
        /// e ordenando do mais recente para o mais antigo.
        /// </summary>
        public List<SaveSlotSummary> GetAllSavedGamesSortedByDate(string accountIdHint = null)
        {
            var seenNames = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var candidates = new List<KeyValuePair<string, int>>();

            for (int i = 1; i <= TotalManualSaveSlots; i++)
            {
                string slotName = GetManualSlotName(i);
                if (seenNames.Add(slotName))
                    candidates.Add(new KeyValuePair<string, int>(slotName, i));
            }

            try
            {
                if (Directory.Exists(_baseDirectory))
                {
                    foreach (string file in Directory.GetFiles(_baseDirectory, "save_slot_*.json"))
                    {
                        string name = Path.GetFileNameWithoutExtension(file);
                        if (string.IsNullOrWhiteSpace(name)) continue;
                        if (TryParseAnyManualSlotIndex(name, out int idx) && seenNames.Add(name))
                            candidates.Add(new KeyValuePair<string, int>(name, idx));
                    }

                    foreach (string file in Directory.GetFiles(_baseDirectory, "cp_*.json"))
                    {
                        string name = Path.GetFileNameWithoutExtension(file);
                        if (string.IsNullOrWhiteSpace(name)) continue;
                        if (seenNames.Add(name))
                            candidates.Add(new KeyValuePair<string, int>(name, 0));
                    }

                    foreach (string file in Directory.GetFiles(_baseDirectory, "checkpoint_slot_*.json"))
                    {
                        string name = Path.GetFileNameWithoutExtension(file);
                        if (string.IsNullOrWhiteSpace(name)) continue;
                        if (seenNames.Add(name))
                            candidates.Add(new KeyValuePair<string, int>(name, 0));
                    }

                    string bossPath = GetPath(BossAutoCheckpointSlotName);
                    if (File.Exists(bossPath) && seenNames.Add(BossAutoCheckpointSlotName))
                        candidates.Add(new KeyValuePair<string, int>(BossAutoCheckpointSlotName, 0));
                }
            }
            catch
            {
                // Pasta inacessível: mantém candidatos já coletados
            }

            var entries = new List<SavedGameEntry>();
            var manualEntries = new List<SavedGameEntry>();

            for (int i = 0; i < candidates.Count; i++)
            {
                string slotName = candidates[i].Key;
                int manualIndex = candidates[i].Value;

                if (!TryReadSlotMetadata(slotName, out var summary, accountIdHint) || summary == null || !summary.Exists)
                    continue;

                summary.SlotIndex = manualIndex;
                summary.SlotName = slotName;

                string path = GetPath(slotName);
                DateTime writeUtc = DateTime.MinValue;
                try { writeUtc = File.GetLastWriteTimeUtc(path); } catch (Exception ex) { Debug.LogWarning("[SaveRepository] " + ex.GetType().Name + " reading mtime for " + slotName + ": " + ex.Message); }

                if (string.IsNullOrWhiteSpace(summary.SavedAtIso))
                    summary.SavedAtIso = writeUtc.ToString("O", CultureInfo.InvariantCulture);

                bool hasParsedDate = TryParseSavedAtUtc(summary.SavedAtIso, out DateTime parsedUtc);
                var entry = new SavedGameEntry
                {
                    Summary = summary,
                    WriteUtc = writeUtc,
                    CleanCampaignId = SanitizeCampaignId(summary.CampaignId),
                    HasParsedDate = hasParsedDate,
                    ParsedUtc = parsedUtc
                };

                entries.Add(entry);
                if (manualIndex >= 1)
                    manualEntries.Add(entry);
            }

            var filtered = new List<SavedGameEntry>(entries.Count);
            for (int i = 0; i < entries.Count; i++)
            {
                var item = entries[i];
                if (item.Summary.SlotIndex == 0)
                {
                    bool duplicatedByManualBurst = false;
                    if (!string.IsNullOrEmpty(item.CleanCampaignId))
                    {
                        for (int m = 0; m < manualEntries.Count; m++)
                        {
                            var manual = manualEntries[m];
                            if (!string.Equals(item.CleanCampaignId, manual.CleanCampaignId, StringComparison.OrdinalIgnoreCase))
                                continue;
                            if (!string.Equals(item.Summary.LocationLabel ?? "", manual.Summary.LocationLabel ?? "", StringComparison.Ordinal))
                                continue;
                            if (!string.Equals(item.Summary.ActiveSceneName ?? "", manual.Summary.ActiveSceneName ?? "", StringComparison.Ordinal))
                                continue;

                            bool timeClose;
                            if (item.HasParsedDate && manual.HasParsedDate)
                                timeClose = Math.Abs((item.ParsedUtc - manual.ParsedUtc).TotalMilliseconds) <= 2000.0;
                            else
                                timeClose = string.Equals(item.Summary.SavedAtIso ?? "", manual.Summary.SavedAtIso ?? "", StringComparison.Ordinal);

                            if (timeClose)
                            {
                                duplicatedByManualBurst = true;
                                break;
                            }
                        }
                    }

                    if (duplicatedByManualBurst)
                        continue;
                }

                filtered.Add(item);
            }

            filtered.Sort((a, b) =>
            {
                int cmp = CompareSavedTimestamps(b.Summary.SavedAtIso, a.Summary.SavedAtIso);
                if (cmp != 0) return cmp;
                cmp = b.WriteUtc.CompareTo(a.WriteUtc);
                if (cmp != 0) return cmp;
                bool aManual = a.Summary.SlotIndex >= 1;
                bool bManual = b.Summary.SlotIndex >= 1;
                if (aManual != bManual) return aManual ? -1 : 1;
                cmp = a.Summary.SlotIndex.CompareTo(b.Summary.SlotIndex);
                if (cmp != 0) return cmp;
                return string.CompareOrdinal(a.Summary.SlotName ?? "", b.Summary.SlotName ?? "");
            });

            var result = new List<SaveSlotSummary>(filtered.Count);
            for (int i = 0; i < filtered.Count; i++)
                result.Add(filtered[i].Summary);
            return result;
        }

        /// <summary>
        /// Procura o Save Game mais recente em toda a pasta do jogador: avalia os 4 slots manuais
        /// (<c>save_slot_1..4</c>) e também qualquer save de checkpoint de campanha (<c>cp_*.json</c>),
        /// garantindo que "Continuar" sempre recarregue o progresso mais atual gravado em qualquer Checkpoint.
        /// </summary>
        public bool FindMostRecentSaveAcrossAll(
            out string bestSlotName,
            out int manualSlotIndex,
            out SaveSlotSummary bestSummary,
            string accountIdHint = null)
        {
            bestSlotName = null;
            manualSlotIndex = 0;
            bestSummary = null;
            string bestIso = "";
            DateTime bestWriteUtc = DateTime.MinValue;

            for (int i = 1; i <= TotalManualSaveSlots; i++)
            {
                string slotName = GetManualSlotName(i);
                if (!TryReadSlotMetadata(slotName, out var summary, accountIdHint) || summary == null || !summary.Exists)
                    continue;
                string iso = summary.SavedAtIso ?? "";
                DateTime writeUtc = File.GetLastWriteTimeUtc(GetPath(slotName));
                int isoCmp = CompareSavedTimestamps(iso, bestIso);
                if (bestSummary == null || isoCmp > 0 || (isoCmp == 0 && writeUtc >= bestWriteUtc))
                {
                    bestIso = iso;
                    bestWriteUtc = writeUtc;
                    bestSlotName = slotName;
                    manualSlotIndex = i;
                    bestSummary = summary;
                }
            }

            try
            {
                if (Directory.Exists(_baseDirectory))
                {
                    foreach (string file in Directory.GetFiles(_baseDirectory, "cp_*.json"))
                    {
                        string cpSlot = Path.GetFileNameWithoutExtension(file);
                        if (string.IsNullOrWhiteSpace(cpSlot)) continue;
                        if (!TryReadSlotMetadata(cpSlot, out var cpSummary, accountIdHint) || cpSummary == null || !cpSummary.Exists)
                            continue;
                        string iso = cpSummary.SavedAtIso ?? "";
                        DateTime writeUtc = File.GetLastWriteTimeUtc(file);
                        int isoCmp = CompareSavedTimestamps(iso, bestIso);
                        bool sameCampaignAsBest = bestSummary != null
                            && !string.IsNullOrWhiteSpace(bestSummary.CampaignId)
                            && string.Equals(SanitizeCampaignId(bestSummary.CampaignId), SanitizeCampaignId(cpSummary.CampaignId), StringComparison.OrdinalIgnoreCase);

                        bool isNewer;
                        if (bestSummary == null)
                        {
                            isNewer = true;
                        }
                        else if (sameCampaignAsBest)
                        {
                            // Preserva o slot manual visível quando o auto-checkpoint pertence ao mesmo disparo de ActivateAndPersistCheckpoint.
                            bool sameCheckpointBurst = false;
                            if (TryParseSavedAtUtc(bestIso, out DateTime bestDt) && TryParseSavedAtUtc(iso, out DateTime cpDt))
                            {
                                double deltaMs = (cpDt - bestDt).TotalMilliseconds;
                                sameCheckpointBurst = deltaMs >= 0.0 && deltaMs <= 1000.0
                                    && string.Equals(bestSummary.LocationLabel ?? "", cpSummary.LocationLabel ?? "", StringComparison.Ordinal)
                                    && string.Equals(bestSummary.ActiveSceneName ?? "", cpSummary.ActiveSceneName ?? "", StringComparison.Ordinal);
                            }
                            else if (isoCmp == 0)
                            {
                                sameCheckpointBurst = true;
                            }
                            isNewer = !sameCheckpointBurst && (isoCmp > 0 || (isoCmp == 0 && writeUtc > bestWriteUtc));
                        }
                        else
                        {
                            isNewer = isoCmp > 0 || (isoCmp == 0 && writeUtc > bestWriteUtc);
                        }
                        if (isNewer)
                        {
                            bestIso = iso;
                            bestWriteUtc = writeUtc;
                            bestSlotName = cpSlot;
                            manualSlotIndex = 0;
                            bestSummary = cpSummary;
                        }
                    }
                }
            }
            catch
            {
                // Pasta inacessível: mantém resultado dos slots manuais
            }

            return bestSummary != null && !string.IsNullOrEmpty(bestSlotName);
        }

        public bool HasAnySaveAcrossAll(string accountIdHint = null)
        {
            if (FindMostRecentSaveAcrossAll(out _, out _, out _, accountIdHint))
                return true;
            return Exists("save_slot_1");
        }

        public string SerializeToJson(GameSession session)
        {
            if (session == null) throw new ArgumentNullException(nameof(session));
            var snap = new GameSaveSnapshot
            {
                Version = 8,
                CampaignId = session.EnsureCampaignId(),
                AccountId = session.ActiveAccountId ?? "",
                ActiveSaveSlot = session.ActiveSaveSlot,
                ActiveSceneName = session.CurrentSaveSceneName ?? "",
                SavedAtIso = DateTime.UtcNow.ToString("yyyy-MM-ddTHH:mm:ss.fffZ", CultureInfo.InvariantCulture),
                LocationLabel = string.IsNullOrWhiteSpace(session.CurrentSaveLocationLabel)
                    ? (session.ActivePlanet != null ? session.ActivePlanet.Name : "Khar-Dûn")
                    : session.CurrentSaveLocationLabel,
                Stamina = session.Stamina,
                HeroMapTile = session.HeroMapTile,
                HeroWorldX = session.HeroWorldX,
                HeroWorldZ = session.HeroWorldZ,
                HeroYawDegrees = session.HeroYawDegrees,
                HasExactWorldPos = true,
                ActiveMotherShipDeck = (int)session.ActiveMotherShipDeck,
                HasActiveMotherShipDeck = true,
                Clock = session.Clock,
                Inventory = session.Inventory,
                Livestock = session.Livestock,
                Upgrades = session.Upgrades,
                HasBaseUpgradeState = session.Upgrades != null,
                BaseUpgradeState = session.Upgrades != null ? session.Upgrades.ExportSnapshot() : null,
                ResourceMine = session.ResourceMine,
                BarracksAndFleet = session.BarracksAndFleet,
                Hangar = session.Hangar,
                MedicalBackpack = session.MedicalBackpack,
                Galaxy = session.Galaxy,
                Trade = session.Trade,
                Story = session.Story,
                MainStory = session.MainStory,
                SideQuests = session.SideQuests,
                DailyMissions = session.DailyMissions,
                Bestiary = session.Bestiary,
                TreasureChests = CloneTreasureChestState(session.TreasureChests),
                KoorDwarfMerchant = CloneKoorDwarfMerchant(session.KoorDwarfMerchant),
                CustomNpcShops = CloneCustomNpcShops(session.CustomNpcShops),
                CenarioCBossDilemma = session.CenarioCBossDilemma,
                Chapter01Trilogy = session.Chapter01Trilogy,
                VaelMoraProgressSerialized = session.VaelMoraProgressSerialized ?? "",
                FerrumIXProgressSerialized = session.FerrumIXProgressSerialized ?? "",
                NoZeroProgressSerialized = session.NoZeroProgressSerialized ?? "",
                MiragemProgressSerialized = session.MiragemProgressSerialized ?? "",
                SelvaVyrProgressSerialized = session.SelvaVyrProgressSerialized ?? "",
                FendaDestrocosProgressSerialized = session.FendaDestrocosProgressSerialized ?? "",
                EclipsePerpetuoProgressSerialized = session.EclipsePerpetuoProgressSerialized ?? "",
                MarDeNevoaProgressSerialized = session.MarDeNevoaProgressSerialized ?? "",
                CoracaoAnuProgressSerialized = session.CoracaoAnuProgressSerialized ?? "",
                PlanetaryQuestsProgressSerialized = session.PlanetaryQuestsProgressSerialized ?? "",
                Journey = session.Journey,
                Avatar = session.Avatar != null ? session.Avatar.Clone() : null,
                WeaponEnchants = session.WeaponEnchants,
                PlanetConquest = session.PlanetConquest,
                CosmicStory = session.CosmicStory,
                SpaceBounties = session.SpaceBounties,
                HabitatDiscovery = session.HabitatDiscovery != null ? session.HabitatDiscovery.Clone() : new HabitatDiscoveryProgress(),
                CrystalDust = session.CrystalDust,
                PvPProfile = session.PvPProfile,
                Squad = session.PlayerSquad != null ? new List<CombatUnitState>(session.PlayerSquad) : new List<CombatUnitState>(),
                ReserveSquad = session.ReserveSquad != null ? new List<CombatUnitState>(session.ReserveSquad) : new List<CombatUnitState>(),
                PartyVitalsAtSave = session.PlayerSquad != null ? ConsumableAndFoodRules.CapturePartyVitals(session.PlayerSquad) : new List<PartyVitalSnapshot>(),
                LastCheckpointSocketName = session.LastCheckpointSocketName,
                AutoSavedFirstEntryPlanets = session.AutoSavedFirstEntryPlanets != null
                    ? new List<string>(session.AutoSavedFirstEntryPlanets)
                    : new List<string>(),
                ColonizedExplorationPlanetIds = session.ColonizedExplorationPlanetIds != null
                    ? new List<string>(session.ColonizedExplorationPlanetIds)
                    : new List<string>(),
                CompletedAureaNexoContractIds = session.CompletedAureaNexoContractIds != null
                    ? new List<string>(session.CompletedAureaNexoContractIds)
                    : new List<string>(),
                CosmicMapMinigamePiecesCollected = Math.Max(0, Math.Min(GameSession.CosmicMapMinigameRequiredPieces, session.CosmicMapMinigamePiecesCollected)),
                SecretPlanetAetherUnlocked = session.SecretPlanetAetherUnlocked
                    || session.CosmicMapMinigamePiecesCollected >= GameSession.CosmicMapMinigameRequiredPieces,
                SecretPlanetClaimedRelics = session.SecretPlanetClaimedRelics != null
                    ? new List<string>(session.SecretPlanetClaimedRelics)
                    : new List<string>(),
                SecretPlanetDefeatedGuardians = session.SecretPlanetDefeatedGuardians != null
                    ? new List<string>(session.SecretPlanetDefeatedGuardians)
                    : new List<string>(),
                DefeatedArchonGeneralIds = session.DefeatedArchonGeneralIds != null
                    ? new List<string>(session.DefeatedArchonGeneralIds)
                    : new List<string>(),
                ArchonBaseVisited = session.ArchonBaseVisited,
                StarMapSecretDiscoveries = session.StarMapSecretDiscoveries != null
                    ? new List<string>(session.StarMapSecretDiscoveries)
                    : new List<string>(),
                PreferredWavePreset = string.IsNullOrWhiteSpace(session.PreferredWavePreset) ? "Balanced" : session.PreferredWavePreset,
                ActiveEvent = session.Events != null ? session.Events.CurrentEvent : null,
                HasActiveEvent = session.Events != null && session.Events.CurrentEvent != null,
                HasAutoSavedSpaceEntry = session.HasAutoSavedSpaceEntry,
                HasSavedGameMode = true,
                SavedGameMode = (int)session.CurrentMode,
                HasSavedIsInsideMotherShip = true,
                SavedIsInsideMotherShip = session.IsInsideMotherShip,
                PendingCosmicStoryActId = session.PendingCosmicStoryActId ?? ""
            };

            SpaceFlightSaveSnapshot spaceSnapshot = session.GetCapturedSpaceFlightStateForSave();
            if (spaceSnapshot != null)
            {
                snap.HasSpaceFlightState = true;
                snap.SpaceFlightState = spaceSnapshot;
            }

            if (session.BossBuffWarningShownIds != null)
            {
                var seenBossIds = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                foreach (var id in session.BossBuffWarningShownIds)
                {
                    if (string.IsNullOrWhiteSpace(id)) continue;
                    string trimmed = id.Trim();
                    if (seenBossIds.Add(trimmed))
                        snap.BossBuffWarningShownIds.Add(trimmed);
                }
                snap.BossBuffWarningShownIds.Sort(StringComparer.OrdinalIgnoreCase);
            }

            if (session.CompletedNpcFirstConversationIds != null)
            {
                var seenNpcIds = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                foreach (var id in session.CompletedNpcFirstConversationIds)
                {
                    if (string.IsNullOrWhiteSpace(id)) continue;
                    string trimmed = id.Trim();
                    if (seenNpcIds.Add(trimmed))
                        snap.CompletedNpcFirstConversationIds.Add(trimmed);
                }
                snap.CompletedNpcFirstConversationIds.Sort(StringComparer.OrdinalIgnoreCase);
            }

            if (session.PhaseEnigmaSolvedFlags != null)
            {
                foreach (var kv in session.PhaseEnigmaSolvedFlags)
                {
                    if (string.IsNullOrWhiteSpace(kv.Key)) continue;
                    snap.PhaseEnigmaSolvedFlags.Add(new PhaseEnigmaSolvedFlagDto
                    {
                        EnigmaId = kv.Key.Trim(),
                        Solved = kv.Value
                    });
                }
            }

            if (session.PlanetGrids != null)
            {
                foreach (var kv in session.PlanetGrids)
                {
                    if (string.IsNullOrEmpty(kv.Key) || kv.Value == null) continue;
                    var exported = kv.Value.ExportModifiedChunks();
                    if (exported == null || exported.Count == 0) continue;

                    var pDto = new SerializedPlanetGridDto { PlanetId = kv.Key };
                    foreach (var c in exported)
                    {
                        if (string.IsNullOrEmpty(c.Key) || c.Value == null) continue;
                        pDto.ModifiedChunks.Add(new SerializedChunkDto
                        {
                            ChunkKey = c.Key,
                            Cells = c.Value
                        });
                    }
                    if (pDto.ModifiedChunks.Count > 0)
                        snap.PlanetGrids.Add(pDto);
                }
            }

            if (snap.Inventory != null)
            {
                snap.Inventory.Stacks ??= new List<ItemStack>();
                snap.Inventory.GridPlacements ??= new List<InventoryGridPlacement>();
                snap.Inventory.OverflowMailbox ??= new List<ItemStack>();
                if (snap.Inventory.OwnedPetIds == null)
                    snap.Inventory.OwnedPetIds = new List<string>();
                snap.Inventory.OwnedMountIds ??= new List<string>();
                snap.Inventory.EquippedMountId ??= "";
                snap.Inventory.FarmStacks ??= new List<ItemStack>();
                snap.Inventory.HistoricalStacks ??= new List<ItemStack>();
            }

            if (snap.Upgrades != null)
                snap.Upgrades.ActiveUpgrades ??= new List<BaseModuleUpgradeOrder>();

            if (snap.PlanetConquest != null && snap.PlanetConquest.Records != null)
            {
                for (int i = 0; i < snap.PlanetConquest.Records.Count; i++)
                {
                    var rec = snap.PlanetConquest.Records[i];
                    if (rec == null) continue;
                    rec.UpgradeStartedAtIso ??= "";
                    rec.UpgradeCompletesAtIso ??= "";
                }
            }

            return JsonUtility.ToJson(snap, true);
        }

        public void DeserializeFromJson(GameSession session, string json, bool isRewind = false)
        {
            var snap = JsonUtility.FromJson<GameSaveSnapshot>(json);
            if (snap == null) throw new InvalidDataException("Snapshot JSON inválido.");

            session.PlanetGrids.Clear();
            if (snap.PlanetGrids != null)
            {
                foreach (var pDto in snap.PlanetGrids)
                {
                    if (pDto == null || string.IsNullOrEmpty(pDto.PlanetId) || snap.Galaxy == null) continue;
                    var planet = snap.Galaxy.GetPlanetOrSecret(pDto.PlanetId);
                    if (planet == null) continue;
                    var grid = new WorldGrid3D(planet.SurfaceSeed, planet.Biome);
                    var map = new Dictionary<string, TerrainCell3D[]>();
                    if (pDto.ModifiedChunks != null)
                    {
                        foreach (var c in pDto.ModifiedChunks)
                        {
                            if (c == null || string.IsNullOrEmpty(c.ChunkKey) || c.Cells == null) continue;
                            map[c.ChunkKey] = c.Cells;
                        }
                    }
                    grid.ImportModifiedChunks(map);
                    session.PlanetGrids[pDto.PlanetId] = grid;
                }
            }

            if (snap.Inventory != null)
            {
                snap.Inventory.Stacks ??= new List<ItemStack>();
                snap.Inventory.GridPlacements ??= new List<InventoryGridPlacement>();
                snap.Inventory.OverflowMailbox ??= new List<ItemStack>();
                if (snap.Inventory.OwnedPetIds == null)
                    snap.Inventory.OwnedPetIds = new List<string>();
                snap.Inventory.OwnedMountIds ??= new List<string>();
                snap.Inventory.EquippedMountId ??= "";
                snap.Inventory.FarmStacks ??= new List<ItemStack>();
                snap.Inventory.HistoricalStacks ??= new List<ItemStack>();
                snap.Inventory.MigratePetsFromBag();
                snap.Inventory.MigrateFarmItemsFromBag();
                snap.Inventory.MigrateHistoricalItemsFromBag();
            }

            if (snap.HasBaseUpgradeState && snap.BaseUpgradeState != null)
            {
                snap.Upgrades ??= new BaseUpgradeManager();
                snap.Upgrades.ApplySnapshot(snap.BaseUpgradeState);
            }
            else if (snap.Upgrades != null)
            {
                snap.Upgrades.ActiveUpgrades ??= new List<BaseModuleUpgradeOrder>();
            }

            if (snap.PlanetConquest != null && snap.PlanetConquest.Records != null)
            {
                for (int i = 0; i < snap.PlanetConquest.Records.Count; i++)
                {
                    var rec = snap.PlanetConquest.Records[i];
                    if (rec == null) continue;
                    rec.UpgradeStartedAtIso ??= "";
                    rec.UpgradeCompletesAtIso ??= "";
                }
            }

            session.RestoreCoreState(
                snap.Clock,
                snap.Inventory,
                snap.Livestock,
                snap.Upgrades,
                snap.Galaxy,
                snap.Trade,
                snap.Squad,
                snap.HasActiveEvent ? snap.ActiveEvent : null,
                snap.Stamina,
                snap.Story,
                snap.PvPProfile,
                snap.ResourceMine,
                snap.BarracksAndFleet,
                snap.MedicalBackpack,
                snap.Hangar,
                snap.CrystalDust,
                snap.MainStory,
                snap.SideQuests,
                snap.DailyMissions);
            session.RestoreBestiaryState(snap.Bestiary);
            session.RestoreTreasureChestState(snap.TreasureChests);
            session.RestoreKoorDwarfMerchantState(CloneKoorDwarfMerchant(snap.KoorDwarfMerchant));
            session.RestoreCustomNpcShops(CloneCustomNpcShops(snap.CustomNpcShops));
            session.RestoreCenarioCBossDilemmaState(snap.CenarioCBossDilemma);
            session.RestoreChapter01TrilogyState(snap.Chapter01Trilogy);
            session.RestoreVaelMoraProgress(snap.VaelMoraProgressSerialized);
            session.RestoreFerrumIXProgress(snap.FerrumIXProgressSerialized);
            session.RestoreNoZeroProgress(snap.NoZeroProgressSerialized);
            session.RestoreMiragemProgress(snap.MiragemProgressSerialized);
            session.RestoreSelvaVyrProgress(snap.SelvaVyrProgressSerialized);
            session.RestoreFendaDestrocosProgress(snap.FendaDestrocosProgressSerialized);
            session.RestoreEclipsePerpetuoProgress(snap.EclipsePerpetuoProgressSerialized);
            session.RestoreMarDeNevoaProgress(snap.MarDeNevoaProgressSerialized);
            session.RestoreCoracaoAnuProgress(snap.CoracaoAnuProgressSerialized);
            session.RestorePlanetaryQuestsProgress(snap.PlanetaryQuestsProgressSerialized);
            session.RestoreJourneyState(snap.Journey);
            session.RestoreAvatarCustomization(snap.Avatar);
            session.RestoreWeaponEnchants(snap.WeaponEnchants);
            session.RestorePlanetConquestState(snap.PlanetConquest);
            session.RestoreCosmicStoryState(snap.CosmicStory);
            session.RestoreSpaceBountiesState(snap.SpaceBounties);
            session.RestoreHabitatDiscoveryState(snap.HabitatDiscovery);
            session.RestoreReserveSquad(snap.ReserveSquad);
            session.SyncStoryPartySquadForChapter01();
            // Auto-cura e garante sequência cronológica estrita da história (Prólogo -> Cap. I -> Cap. II -> Cap. III..Epílogo)
            session.SynchronizeChronologicalStoryProgress(syncDestinyCrystalGems: false);
            SurvivalNeedsSystem.EnsureSquadCompanionsSatiated(session.PlayerSquad, session.ReserveSquad);
            SessionUnconsolidatedXpRules.EnsureBaselineInitialized(session.PlayerSquad);
            SessionUnconsolidatedXpRules.EnsureBaselineInitialized(session.ReserveSquad);
            // Engaste de Gemas: vincula saves antigos ao item equipado e devolve gemas órfãs/adulteradas à bolsa.
            // (uma chamada só com ativo + reserva: a unicidade dos Cristais do Destino vale para o grupo inteiro)
            var gemUnits = session.PlayerSquad != null
                ? new System.Collections.Generic.List<PlanetDiscover.Core.Combat.CombatUnitState>(session.PlayerSquad)
                : new System.Collections.Generic.List<PlanetDiscover.Core.Combat.CombatUnitState>();
            if (session.ReserveSquad != null)
                gemUnits.AddRange(session.ReserveSquad);
            GemSocketRules.SanitizeParty(gemUnits, session.Inventory);
            session.SyncDestinyCrystalGems(); // fragmentos já coletados → Cristais do Destino na bolsa (migração de saves antigos)
            session.RestoreLostHistoricalItems(); // itens históricos vendidos por versões antigas voltam à bolsa
            session.EnsureProtagonistStarterGear(); // garante Espada & Escudo do Destino equipados em saves antigos (masculino e feminino)

            // Identidade da campanha (auto-migra saves v1..v5 gerando um CampaignId determinístico estável)
            string restoredCampaignId = SanitizeCampaignId(snap.CampaignId);
            if (string.IsNullOrEmpty(restoredCampaignId))
            {
                string seed = $"{snap.SavedAtIso}|{snap.LocationLabel}|{(snap.Squad != null && snap.Squad.Count > 0 ? snap.Squad[0]?.Name : "")}";
                restoredCampaignId = "leg_" + VpsSaveSync.HashRaw(seed).Substring(0, 16);
            }
            session.RestoreCampaignIdentity(restoredCampaignId, snap.ActiveSaveSlot, snap.ActiveSceneName);

            if (!string.IsNullOrWhiteSpace(snap.LocationLabel))
                session.CurrentSaveLocationLabel = snap.LocationLabel;
            session.HeroMapTile = snap.HeroMapTile;
            if (snap.HasExactWorldPos)
            {
                session.HeroWorldX = snap.HeroWorldX;
                session.HeroWorldZ = snap.HeroWorldZ;
                session.HeroYawDegrees = snap.HeroYawDegrees;
            }
            else
            {
                session.HeroWorldX = snap.HeroMapTile.X;
                session.HeroWorldZ = snap.HeroMapTile.Z;
            }
            if (snap.HasActiveMotherShipDeck && Enum.IsDefined(typeof(MotherShipDeckLevel), snap.ActiveMotherShipDeck))
            {
                session.RestoreActiveMotherShipDeck((MotherShipDeckLevel)snap.ActiveMotherShipDeck);
            }
            else
            {
                session.RestoreActiveMotherShipDeck(MotherShipDeckLevel.Level2_EngineRoom);
            }
            session.LastCheckpointSocketName = string.IsNullOrWhiteSpace(snap.LastCheckpointSocketName)
                ? ""
                : snap.LastCheckpointSocketName;
            session.RestoreAutoSavedFirstEntryPlanets(snap.AutoSavedFirstEntryPlanets);
            session.RestoreAutoSavedSpaceEntry(snap.HasAutoSavedSpaceEntry);
            if (snap.HasSavedGameMode && Enum.IsDefined(typeof(GameModeState), snap.SavedGameMode))
                session.CurrentMode = TerraNovaFlowRules.SanitizeRestoredMode((GameModeState)snap.SavedGameMode);
            if (snap.HasSavedIsInsideMotherShip)
                session.RestoreIsInsideMotherShip(snap.SavedIsInsideMotherShip);
            session.PendingCosmicStoryActId = snap.PendingCosmicStoryActId ?? "";
            if (session.CurrentMode == GameModeState.SpaceFlight3D && snap.HasSpaceFlightState && snap.SpaceFlightState != null)
                session.StagePendingSpaceFlightState(snap.SpaceFlightState);
            else
                session.ClearPendingSpaceFlightState();
            session.RestoreColonizedExplorationPlanetIds(snap.ColonizedExplorationPlanetIds);
            session.RestoreCompletedAureaNexoContractIds(snap.CompletedAureaNexoContractIds);
            session.RestoreCosmicMapMinigameProgress(snap.CosmicMapMinigamePiecesCollected, snap.SecretPlanetAetherUnlocked);
            session.RestoreExtendedMetaProgress(
                snap.SecretPlanetClaimedRelics,
                snap.SecretPlanetDefeatedGuardians,
                snap.DefeatedArchonGeneralIds,
                snap.ArchonBaseVisited,
                snap.StarMapSecretDiscoveries,
                snap.PreferredWavePreset);
            session.RestoreBossBuffWarningShownIds(snap.BossBuffWarningShownIds);
            session.RestoreCompletedNpcFirstConversationIds(snap.CompletedNpcFirstConversationIds);
            session.RestorePhaseEnigmaSolvedFlags(snap.PhaseEnigmaSolvedFlags);
            session.LastLoadedPartyVitals = snap.PartyVitalsAtSave;
            if (!isRewind && Application.isPlaying && VpsAccountBackend.ActiveBackend != null && VpsAccountBackend.ActiveBackend.IsOnline)
            {
                VpsAccountBackend.ActiveBackend.SyncGameProfileAndClaimPortalPurchases(session);
                if (QaSandboxAccountGrantRules.IsQaTesterEmail(VpsAccountBackend.ActiveBackend.ActiveRemoteEmail)
                    && (session.Inventory == null || !session.Inventory.InfiniteBackpack))
                {
                    session.ApplyQaSandboxGrant(autoPersist: false);
                }
            }
        }

        private static TreasureChestProgressState CloneTreasureChestState(TreasureChestProgressState source)
        {
            if (source == null) return null;

            var openedCopy = source.OpenedChestIds != null
                ? new List<string>(source.OpenedChestIds)
                : new List<string>();

            var pendingCopy = new List<TreasureChestWorldNode>();
            if (source.PendingDynamicChests != null)
            {
                for (int i = 0; i < source.PendingDynamicChests.Count; i++)
                {
                    var node = source.PendingDynamicChests[i];
                    if (node == null) continue;
                    pendingCopy.Add(new TreasureChestWorldNode
                    {
                        ChestId = node.ChestId,
                        PlanetId = node.PlanetId,
                        DisplayName = node.DisplayName,
                        Kind = node.Kind,
                        IsDynamicDrop = node.IsDynamicDrop,
                        SourceEnemyName = node.SourceEnemyName,
                        WorldX = node.WorldX,
                        WorldZ = node.WorldZ,
                        WorldY = node.WorldY
                    });
                }
            }

            return new TreasureChestProgressState
            {
                OpenedChestIds = openedCopy,
                PendingDynamicChests = pendingCopy,
                TotalChestsOpened = source.TotalChestsOpened,
                TotalJackpotsWon = source.TotalJackpotsWon,
                TotalSuperChestsDropped = source.TotalSuperChestsDropped,
                TotalSuperChestsOpened = source.TotalSuperChestsOpened
            };
        }

        private static KoorDwarfMerchantSystem CloneKoorDwarfMerchant(KoorDwarfMerchantSystem source)
        {
            if (source == null) return null;

            return new KoorDwarfMerchantSystem
            {
                NpcId = string.IsNullOrWhiteSpace(source.NpcId)
                    ? KoorDwarfMerchantSystem.MerchantNpcId
                    : source.NpcId.Trim(),
                DisplayName = source.DisplayName ?? "",
                BuyMarkupMultiplier = source.BuyMarkupMultiplier,
                AffinityXp = source.AffinityXp,
                SellXpDayKey = source.SellXpDayKey,
                SellXpToday = source.SellXpToday,
                AffinityLevelOffset = source.AffinityLevelOffset,
                Location = source.Location,
                IsRescuedToShipEngineRoom = source.IsRescuedToShipEngineRoom,
                SurvivedAloneWithoutRescue = source.SurvivedAloneWithoutRescue,
                HasPlayedShipGratitudeDialogue = source.HasPlayedShipGratitudeDialogue,
                LastRotationCosmicDay = source.LastRotationCosmicDay,
                RotationSeedSalt = source.RotationSeedSalt,
                Stock = CloneMerchantStock(source.Stock),
                BuybackItems = CloneMerchantBuyback(source.BuybackItems)
            };
        }

        private static List<MerchantStockEntry> CloneMerchantStock(List<MerchantStockEntry> source)
        {
            var result = new List<MerchantStockEntry>();
            if (source == null) return result;

            for (int s = 0; s < source.Count; s++)
            {
                var entry = source[s];
                if (entry == null) continue;
                result.Add(new MerchantStockEntry
                {
                    ItemId = entry.ItemId ?? "",
                    DisplayName = entry.DisplayName ?? "",
                    MaxStock = entry.MaxStock,
                    RemainingStock = entry.RemainingStock,
                    NormalBasePrice = entry.NormalBasePrice,
                    MerchantUnitPrice = entry.MerchantUnitPrice
                });
            }

            return result;
        }

        private static List<MerchantBuybackEntry> CloneMerchantBuyback(List<MerchantBuybackEntry> source)
        {
            var result = new List<MerchantBuybackEntry>();
            if (source == null) return result;

            for (int b = 0; b < source.Count; b++)
            {
                var item = source[b];
                if (item == null) continue;
                result.Add(new MerchantBuybackEntry
                {
                    ItemId = item.ItemId ?? "",
                    DisplayName = item.DisplayName ?? "",
                    Quantity = item.Quantity,
                    SoldUnitSovereigns = item.SoldUnitSovereigns,
                    BuybackUnitSovereigns = item.BuybackUnitSovereigns,
                    Quality = item.Quality
                });
            }

            return result;
        }

        private static List<NpcMerchantShop> CloneCustomNpcShops(List<NpcMerchantShop> source)
        {
            var result = new List<NpcMerchantShop>();
            if (source == null) return result;

            var seenIds = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            for (int i = 0; i < source.Count; i++)
            {
                var shop = source[i];
                if (shop == null || string.IsNullOrWhiteSpace(shop.NpcId)) continue;
                string normalizedId = shop.NpcId.Trim();
                if (!seenIds.Add(normalizedId)) continue;

                var clone = new NpcMerchantShop
                {
                    NpcId = normalizedId,
                    DisplayName = shop.DisplayName ?? "",
                    BuyMarkupMultiplier = shop.BuyMarkupMultiplier,
                    AffinityXp = shop.AffinityXp,
                    SellXpDayKey = shop.SellXpDayKey,
                    SellXpToday = shop.SellXpToday,
                    AffinityLevelOffset = shop.AffinityLevelOffset,
                    Stock = CloneMerchantStock(shop.Stock),
                    BuybackItems = CloneMerchantBuyback(shop.BuybackItems)
                };

                result.Add(clone);
            }

            return result;
        }

        public bool Save(GameSession session, string slotName = "save_slot_1")
        {
            // Mundo dos Sonhos nunca é salvo: o último save continua sendo o do mundo real (antes do Rest).
            if (PlanetDiscover.Core.Dream.DreamWorldState.IsDreaming)
            {
                Debug.Log("[Save] ignorado: o Portador está sonhando (" + slotName + ").");
                return false;
            }
            string json = SerializeToJson(session);
            string encrypted = "ENC1:" + CryptoVault.EncryptAndSignPayload(json, slotName);
            WriteFileAtomically(GetPath(slotName), encrypted);
            RaiseSlotWritten(slotName, encrypted);
            return true;
        }

        public void WriteCheckpointEnvelope(string slotName, string encryptedEnvelope)
        {
            if (string.IsNullOrEmpty(slotName) || string.IsNullOrEmpty(encryptedEnvelope)) return;
            string rawChk = "CHK1:" + encryptedEnvelope;
            WriteFileAtomically(GetPath(slotName), rawChk);
            RaiseSlotWritten(slotName, rawChk);
        }

        public bool Load(GameSession session, string slotName = "save_slot_1")
        {
            if (session == null) return false;
            // Carregar um save acorda o herói (o save manda na cena/posição).
            PlanetDiscover.Core.Dream.DreamWorldState.ForceAwake();
            string path = GetPath(slotName);
            if (!File.Exists(path)) return false;
            string raw = File.ReadAllText(path);
            if (string.IsNullOrWhiteSpace(raw)) return false;

            if (raw.StartsWith("CHK1:", StringComparison.Ordinal))
            {
                string envelope = raw.Substring(5).Trim();
                string accountId = string.IsNullOrWhiteSpace(session?.ActiveAccountId) ? "DEFAULT_ACC" : session.ActiveAccountId;
                if (!CryptoVault.VerifyAndDecryptPayload(envelope, out string unwrapped, accountId))
                    return false;

                if (string.IsNullOrEmpty(unwrapped))
                    return false;

                string[] parts = unwrapped.Split(new[] { '|' }, 4);
                if (parts.Length != 4 || !long.TryParse(parts[0], out long version) || string.IsNullOrWhiteSpace(parts[3]))
                    return false;

                string discId = parts[1];
                string planetId = parts[2];
                string plainJson = parts[3];

                if (session?.CheckpointVault == null)
                    return false;

                var restoredDisc = session.CheckpointVault.RestoreLoadedCheckpoint(
                    accountId,
                    discId,
                    planetId,
                    version,
                    envelope);

                if (restoredDisc == null)
                    return false;

                DeserializeFromJson(session, plainJson);
                session.CheckpointVault.BindLastActivatedCampaignId(session.CampaignId);

                if (session.CurrentMode != GameModeState.SpaceFlight3D)
                {
                    session.HeroWorldX = restoredDisc.Position3D.X;
                    session.HeroWorldZ = restoredDisc.Position3D.Z;
                    session.HeroMapTile = new TileCoord(
                        (int)Math.Round(restoredDisc.Position3D.X),
                        (int)Math.Round(restoredDisc.Position3D.Z));
                }
                return true;
            }

            string json = raw;
            if (raw.StartsWith("ENC1:", StringComparison.Ordinal))
            {
                string envelope = raw.Substring(5);
                if (!CryptoVault.VerifyAndDecryptPayload(envelope, out json, slotName))
                    throw new SecurityException("Save file adulterado ou assinatura HMAC-SHA256 inválida!");
            }
            DeserializeFromJson(session, json);
            return true;
        }

        /// <summary>
        /// Salva o progresso do jogo SOMENTE se o jogador estiver sobre um Disco de Checkpoint ativo.
        /// Criptografa em AES-256 e assina com HMAC-SHA256.
        /// </summary>
        public bool SaveAtCheckpointDiscOnly(
            GameSession session,
            CheckpointDiscSaveSystem checkpointSystem,
            string currentPlanetId,
            CosmicVec3 playerPos,
            string accountId,
            out CheckpointDiscNode activatedDisc,
            out string bannerMessage,
            string slotName = "checkpoint_slot_1")
        {
            string plainJson = SerializeToJson(session);
            if (!checkpointSystem.TrySaveProgressAtCheckpointDisc(
                    currentPlanetId,
                    playerPos,
                    plainJson,
                    accountId,
                    out activatedDisc,
                    out string encryptedEnvelope,
                    out bannerMessage))
            {
                return false;
            }

            string rawChk = "CHK1:" + encryptedEnvelope;
            WriteFileAtomically(GetPath(slotName), rawChk);
            RaiseSlotWritten(slotName, rawChk);
            return true;
        }

        /// <summary>
        /// Chamado quando o jogador morre: descarta progresso não salvo, valida o HMAC-SHA256 do último Disco de Checkpoint
        /// e restaura o estado e coordenadas do jogador naquele Checkpoint.
        /// </summary>
        public bool RespawnAtLastCheckpointOnDeath(
            GameSession session,
            CheckpointDiscSaveSystem checkpointSystem,
            string accountId,
            out CheckpointDiscNode respawnDisc,
            out CosmicVec3 respawnPos,
            out string statusMessage,
            string currentPlanetId = null)
        {
            string planetId = !string.IsNullOrEmpty(currentPlanetId)
                ? currentPlanetId
                : session?.ActivePlanet?.PlanetId;

            if (!checkpointSystem.RespawnAtLastCheckpointOnDeath(
                    accountId,
                    planetId,
                    out respawnDisc,
                    out respawnPos,
                    out string restoredJson,
                    out statusMessage))
            {
                return false;
            }

            if (!string.IsNullOrEmpty(restoredJson))
            {
                DeserializeFromJson(session, restoredJson, isRewind: true);
            }
            if (session != null)
            {
                bool hasSnap = !string.IsNullOrEmpty(restoredJson);
                ConsumableAndFoodRules.ApplyRewoundPartyVitals(session.PlayerSquad, session.LastLoadedPartyVitals, hasSnap);
            }
            if (session != null && session.CurrentMode != GameModeState.SpaceFlight3D)
            {
                session.HeroWorldX = respawnPos.X;
                session.HeroWorldZ = respawnPos.Z;
                session.HeroMapTile = new TileCoord((int)Math.Round(respawnPos.X), (int)Math.Round(respawnPos.Z));
            }
            return true;
        }
    }
}
