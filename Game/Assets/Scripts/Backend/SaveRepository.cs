using System;
using System.Collections.Generic;
using System.IO;
using PlanetDiscover.Core.Base;
using PlanetDiscover.Core.Combat;
using PlanetDiscover.Core.Cosmos;
using PlanetDiscover.Core.Farming;
using PlanetDiscover.Core.Items;
using PlanetDiscover.Core.PvP;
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
                snap.Hangar);
            session.HeroMapTile = snap.HeroMapTile;
            session.HeroWorldX = snap.HeroMapTile.X;
            session.HeroWorldZ = snap.HeroMapTile.Z;
        }

        public bool Save(GameSession session, string slotName = "save_slot_1")
        {
            Directory.CreateDirectory(_baseDirectory);
            string json = SerializeToJson(session);
            File.WriteAllText(GetPath(slotName), json);
            return true;
        }

        public bool Load(GameSession session, string slotName = "save_slot_1")
        {
            string path = GetPath(slotName);
            if (!File.Exists(path)) return false;
            string json = File.ReadAllText(path);
            DeserializeFromJson(session, json);
            return true;
        }
    }
}
