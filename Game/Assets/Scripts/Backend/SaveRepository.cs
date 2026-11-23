using System;
using System.Collections.Generic;
using System.IO;
using PlanetDiscover.Core.Base;
using PlanetDiscover.Core.Combat;
using PlanetDiscover.Core.Cosmos;
using PlanetDiscover.Core.Farming;
using PlanetDiscover.Core.Items;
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
    public class GameSaveSnapshot
    {
        public int Version = 2;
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
        public int CrystalDust;
        public PvPRankingProfile PvPProfile;
        public List<CombatUnitState> Squad = new List<CombatUnitState>();
        public ActiveSpecialEvent ActiveEvent;
        public bool HasActiveEvent;
        public List<SerializedPlanetGridDto> PlanetGrids = new List<SerializedPlanetGridDto>();
    }

    /// <summary>
    /// Repositório local em JSON compatível com Desktop e WebGL (Application.persistentDataPath).
    /// </summary>
    public class LocalJsonSaveRepository : IGameRepository
    {
        private readonly string _baseDirectory;

        public LocalJsonSaveRepository(string customDirectory = null)
        {
            _baseDirectory = string.IsNullOrEmpty(customDirectory) ? Application.persistentDataPath : customDirectory;
        }

        private string GetPath(string slotName) => Path.Combine(_baseDirectory, $"{slotName}.json");

        public bool Exists(string slotName = "save_slot_1") => File.Exists(GetPath(slotName));

        public string SerializeToJson(GameSession session)
        {
            var snap = new GameSaveSnapshot
            {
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
                CrystalDust = session.CrystalDust,
                PvPProfile = session.PvPProfile,
                Squad = new List<CombatUnitState>(session.PlayerSquad),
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
            session.HeroMapTile = snap.HeroMapTile;
            session.HeroWorldX = snap.HeroMapTile.X;
            session.HeroWorldZ = snap.HeroMapTile.Z;
        }

        public bool Save(GameSession session, string slotName = "save_slot_1")
        {
            Directory.CreateDirectory(_baseDirectory);
            string json = SerializeToJson(session);
            string encrypted = "ENC1:" + CryptoVault.EncryptAndSignPayload(json, slotName);
            File.WriteAllText(GetPath(slotName), encrypted);
            return true;
        }

        public void WriteCheckpointEnvelope(string slotName, string encryptedEnvelope)
        {
            if (string.IsNullOrEmpty(slotName) || string.IsNullOrEmpty(encryptedEnvelope)) return;
            Directory.CreateDirectory(_baseDirectory);
            File.WriteAllText(GetPath(slotName), "CHK1:" + encryptedEnvelope);
        }

        public bool Load(GameSession session, string slotName = "save_slot_1")
        {
            if (session == null) return false;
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
            File.WriteAllText(GetPath(slotName), "CHK1:" + encryptedEnvelope);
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
            if (session != null && session.PlayerSquad != null)
            {
                for (int i = 0; i < session.PlayerSquad.Count; i++)
                {
                    var u = session.PlayerSquad[i];
                    if (u == null) continue;
                    u.IsDowned = false;
                    u.IsPermanentlyDead = false;
                    u.DownedRoundsRemaining = 0;
                    u.CurrentHp = Math.Max(1, u.CurrentHp);
                }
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
