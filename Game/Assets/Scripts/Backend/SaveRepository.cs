using System;
using System.Collections.Generic;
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
    public class SaveSlotSummary
    {
        public int SlotIndex;       // 1..4
        public string SlotName;     // save_slot_1 .. save_slot_4
        public bool Exists;
        public string HeroName;
        public int HeroLevel;
        public string LocationLabel;
        public string SavedAtIso;
        public bool KorrLoyaltyEarned;
        public bool KorrCityAbandoned;
        public string HeroUnitId;
        public string HeroPortraitId;
        public bool HeroIsFemale;
        public int SquadCount;
        public int Gold;
        public int CosmicDay;
    }

    [Serializable]
    public class GameSaveSnapshot
    {
        public int Version = 5;
        public string SavedAtIso;
        public string LocationLabel;
        public int Stamina;
        public TileCoord HeroMapTile;
        public GalacticClock Clock;
        public InventorySystem Inventory;
        public LivestockSystem Livestock;
        public BaseUpgradeManager Upgrades;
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
        public KharDunCenarioCBossDilemmaState CenarioCBossDilemma;
        public Chapter01TrilogyProgressState Chapter01Trilogy;
        public string VaelMoraProgressSerialized;
        public PlayerJourneyProgressState Journey;
        public AvatarCustomizationData Avatar;
        public WeaponEnchantProgressState WeaponEnchants;
        public PlanetConquestManager PlanetConquest;
        public int CrystalDust;
        public PvPRankingProfile PvPProfile;
        public List<CombatUnitState> Squad = new List<CombatUnitState>();
        public List<CombatUnitState> ReserveSquad = new List<CombatUnitState>();
        public List<PartyVitalSnapshot> PartyVitalsAtSave = new List<PartyVitalSnapshot>();
        public string LastCheckpointSocketName;
        public ActiveSpecialEvent ActiveEvent;
        public bool HasActiveEvent;
        public List<SerializedPlanetGridDto> PlanetGrids = new List<SerializedPlanetGridDto>();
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
            Directory.CreateDirectory(_baseDirectory);
            string path = GetPath(slotName);
            string tmp = path + ".tmp";
            File.WriteAllText(tmp, rawContent);
            if (File.Exists(path)) File.Delete(path);
            File.Move(tmp, path);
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
            string path = GetPath(slotName);
            if (!File.Exists(path)) return false;
            File.Delete(path);
            try { AnySlotDeleted?.Invoke(_baseDirectory, slotName); }
            catch (Exception ex) { Debug.LogWarning("[SaveSync] " + ex.GetType().Name + ": " + ex.Message); }
            return true;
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

        public SaveSlotSummary[] GetAllSlotSummaries()
        {
            var result = new SaveSlotSummary[TotalManualSaveSlots];
            for (int i = 1; i <= TotalManualSaveSlots; i++)
            {
                string slotName = GetManualSlotName(i);
                var summary = new SaveSlotSummary
                {
                    SlotIndex = i,
                    SlotName = slotName,
                    Exists = false,
                    HeroName = "Slot Vazio",
                    HeroLevel = 0,
                    LocationLabel = "—",
                    SavedAtIso = ""
                };

                string path = GetPath(slotName);
                if (File.Exists(path))
                {
                    try
                    {
                        string raw = File.ReadAllText(path);
                        string json = raw;
                        if (raw.StartsWith("ENC1:", StringComparison.Ordinal))
                        {
                            if (!CryptoVault.VerifyAndDecryptPayload(raw.Substring(5), out json, slotName))
                                json = null;
                        }
                        if (!string.IsNullOrEmpty(json))
                        {
                            var snap = JsonUtility.FromJson<GameSaveSnapshot>(json);
                            if (snap != null)
                            {
                                summary.Exists = true;
                                summary.SavedAtIso = snap.SavedAtIso ?? "";
                                summary.LocationLabel = string.IsNullOrWhiteSpace(snap.LocationLabel) ? "Khar-Dûn" : snap.LocationLabel;
                                if (snap.Squad != null && snap.Squad.Count > 0 && snap.Squad[0] != null)
                                {
                                    summary.HeroName = snap.Squad[0].Name;
                                    summary.HeroLevel = snap.Squad[0].Level;
                                    summary.HeroUnitId = snap.Squad[0].UnitId ?? "";
                                    summary.SquadCount = snap.Squad.Count;
                                }
                                if (snap.Journey != null)
                                {
                                    summary.HeroPortraitId = snap.Journey.HeroPortraitId ?? "";
                                    summary.HeroIsFemale = snap.Journey.HeroIsFemale;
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
                        }
                    }
                    catch
                    {
                        // Mantém sumário seguro se o arquivo estiver corrompido
                    }
                }

                result[i - 1] = summary;
            }
            return result;
        }

        public string SerializeToJson(GameSession session)
        {
            var snap = new GameSaveSnapshot
            {
                SavedAtIso = DateTime.UtcNow.ToString("yyyy-MM-ddTHH:mm:ssZ"),
                LocationLabel = string.IsNullOrWhiteSpace(session.CurrentSaveLocationLabel)
                    ? (session.ActivePlanet != null ? session.ActivePlanet.Name : "Khar-Dûn")
                    : session.CurrentSaveLocationLabel,
                Stamina = session.Stamina,
                HeroMapTile = session.HeroMapTile,
                Clock = session.Clock,
                Inventory = session.Inventory,
                Livestock = session.Livestock,
                Upgrades = session.Upgrades,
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
                TreasureChests = session.TreasureChests,
                KoorDwarfMerchant = session.KoorDwarfMerchant,
                CenarioCBossDilemma = session.CenarioCBossDilemma,
                Chapter01Trilogy = session.Chapter01Trilogy,
                VaelMoraProgressSerialized = session.VaelMoraProgressSerialized ?? "",
                Journey = session.Journey,
                Avatar = session.Avatar != null ? session.Avatar.Clone() : null,
                WeaponEnchants = session.WeaponEnchants,
                PlanetConquest = session.PlanetConquest,
                CrystalDust = session.CrystalDust,
                PvPProfile = session.PvPProfile,
                Squad = new List<CombatUnitState>(session.PlayerSquad),
                ReserveSquad = new List<CombatUnitState>(session.ReserveSquad),
                PartyVitalsAtSave = ConsumableAndFoodRules.CapturePartyVitals(session.PlayerSquad),
                LastCheckpointSocketName = session.LastCheckpointSocketName,
                ActiveEvent = session.Events.CurrentEvent,
                HasActiveEvent = session.Events.CurrentEvent != null
            };

            foreach (var kv in session.PlanetGrids)
            {
                var exported = kv.Value.ExportModifiedChunks();
                if (exported.Count == 0) continue;

                var pDto = new SerializedPlanetGridDto { PlanetId = kv.Key };
                foreach (var c in exported)
                {
                    pDto.ModifiedChunks.Add(new SerializedChunkDto
                    {
                        ChunkKey = c.Key,
                        Cells = c.Value
                    });
                }
                snap.PlanetGrids.Add(pDto);
            }

            return JsonUtility.ToJson(snap, true);
        }

        public void DeserializeFromJson(GameSession session, string json)
        {
            var snap = JsonUtility.FromJson<GameSaveSnapshot>(json);
            if (snap == null) throw new InvalidDataException("Snapshot JSON inválido.");

            session.PlanetGrids.Clear();
            foreach (var pDto in snap.PlanetGrids)
            {
                var planet = snap.Galaxy.GetPlanet(pDto.PlanetId);
                if (planet == null) continue;
                var grid = new WorldGrid3D(planet.SurfaceSeed, planet.Biome);
                var map = new Dictionary<string, TerrainCell3D[]>();
                foreach (var c in pDto.ModifiedChunks)
                    map[c.ChunkKey] = c.Cells;
                grid.ImportModifiedChunks(map);
                session.PlanetGrids[pDto.PlanetId] = grid;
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
            session.RestoreKoorDwarfMerchantState(snap.KoorDwarfMerchant);
            session.RestoreCenarioCBossDilemmaState(snap.CenarioCBossDilemma);
            session.RestoreChapter01TrilogyState(snap.Chapter01Trilogy);
            session.RestoreVaelMoraProgress(snap.VaelMoraProgressSerialized);
            session.RestoreJourneyState(snap.Journey);
            session.RestoreAvatarCustomization(snap.Avatar);
            session.RestoreWeaponEnchants(snap.WeaponEnchants);
            session.RestorePlanetConquestState(snap.PlanetConquest);
            session.RestoreReserveSquad(snap.ReserveSquad);
            SurvivalNeedsSystem.EnsureInitialized(session.PlayerSquad);
            SurvivalNeedsSystem.EnsureInitialized(session.ReserveSquad);
            // Engaste de Gemas: vincula saves antigos ao item equipado e devolve gemas órfãs/adulteradas à bolsa.
            // (uma chamada só com ativo + reserva: a unicidade dos Cristais do Destino vale para o grupo inteiro)
            var gemUnits = new System.Collections.Generic.List<PlanetDiscover.Core.Combat.CombatUnitState>(session.PlayerSquad);
            gemUnits.AddRange(session.ReserveSquad);
            GemSocketRules.SanitizeParty(gemUnits, session.Inventory);
            session.SyncDestinyCrystalGems(); // fragmentos já coletados → Cristais do Destino na bolsa (migração de saves antigos)
            session.RestoreLostHistoricalItems(); // itens históricos vendidos por versões antigas voltam à bolsa
            session.EnsureProtagonistStarterGear(); // garante Espada & Escudo do Destino equipados em saves antigos (masculino e feminino)
            if (!string.IsNullOrWhiteSpace(snap.LocationLabel))
                session.CurrentSaveLocationLabel = snap.LocationLabel;
            session.HeroMapTile = snap.HeroMapTile;
            session.HeroWorldX = snap.HeroMapTile.X;
            session.HeroWorldZ = snap.HeroMapTile.Z;
            if (!string.IsNullOrWhiteSpace(snap.LastCheckpointSocketName))
                session.LastCheckpointSocketName = snap.LastCheckpointSocketName;
            session.LastLoadedPartyVitals = snap.PartyVitalsAtSave;
        }

        public bool Save(GameSession session, string slotName = "save_slot_1")
        {
            // Mundo dos Sonhos nunca é salvo: o último save continua sendo o do mundo real (antes do Rest).
            if (PlanetDiscover.Core.Dream.DreamWorldState.IsDreaming)
            {
                Debug.Log("[Save] ignorado: o Portador está sonhando (" + slotName + ").");
                return false;
            }
            Directory.CreateDirectory(_baseDirectory);
            string json = SerializeToJson(session);
            string encrypted = "ENC1:" + CryptoVault.EncryptAndSignPayload(json, slotName);
            File.WriteAllText(GetPath(slotName), encrypted);
            RaiseSlotWritten(slotName, encrypted);
            return true;
        }

        public void WriteCheckpointEnvelope(string slotName, string encryptedEnvelope)
        {
            if (string.IsNullOrEmpty(slotName) || string.IsNullOrEmpty(encryptedEnvelope)) return;
            Directory.CreateDirectory(_baseDirectory);
            string rawChk = "CHK1:" + encryptedEnvelope;
            File.WriteAllText(GetPath(slotName), rawChk);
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

                session.HeroWorldX = restoredDisc.Position3D.X;
                session.HeroWorldZ = restoredDisc.Position3D.Z;
                session.HeroMapTile = new TileCoord(
                    (int)Math.Round(restoredDisc.Position3D.X),
                    (int)Math.Round(restoredDisc.Position3D.Z));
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

            Directory.CreateDirectory(_baseDirectory);
            string rawChk = "CHK1:" + encryptedEnvelope;
            File.WriteAllText(GetPath(slotName), rawChk);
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
                DeserializeFromJson(session, restoredJson);
            }
            if (session != null)
            {
                bool hasSnap = !string.IsNullOrEmpty(restoredJson);
                ConsumableAndFoodRules.ApplyRewoundPartyVitals(session.PlayerSquad, session.LastLoadedPartyVitals, hasSnap);
            }
            if (session != null)
            {
                session.HeroWorldX = respawnPos.X;
                session.HeroWorldZ = respawnPos.Z;
                session.HeroMapTile = new TileCoord((int)Math.Round(respawnPos.X), (int)Math.Round(respawnPos.Z));
            }
            return true;
        }
    }
}
