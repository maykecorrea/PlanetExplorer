using System;
using System.Collections.Generic;
using PlanetDiscover.Core.Combat;
using PlanetDiscover.Core.World;

namespace PlanetDiscover.Core.PvP
{
    public enum PvPModeType
    {
        RankedBotArena = 0,
        LocalHotseat = 1,
        OnlineMatch = 2
    }

    [Serializable]
    public class PvPRankingProfile
    {
        public string PlayerId = "player_local";
        public string DisplayName = "Kael";
        public int EloRating = 1000;
        public int Wins;
        public int Losses;
        public int WinStreak;

        public string RankTitle
        {
            get
            {
                if (EloRating >= 1500) return "Lenda Cósmica";
                if (EloRating >= 1300) return "Comandante Tático";
                if (EloRating >= 1150) return "Guardião Orbital";
                if (EloRating >= 1025) return "Duelista Estelar";
                return "Recruta da Arena";
            }
        }
    }

    [Serializable]
    public class PvPActionPayload
    {
        public int Seq;
        public string PlayerId;
        public string ActionType; // "move" | "skill" | "wait" | "finish"
        public string UnitId;
        public string SkillId;
        public int TargetX;
        public int TargetZ;
        public string DeclaredWinnerId;
    }

    public class PvPMatchContext
    {
        public string MatchId;
        public PvPModeType Mode;
        public WorldGrid3D ArenaGrid;
        public int LocalTeamIndex = 1; // 1 = Blue (IsPlayerTeam true), 2 = Red (IsPlayerTeam false)
        public bool BalancedRules;
        public int LastProcessedSeq;
        public string OpponentName = "Rival Estelar";
        public int OpponentElo = 1000;
        public bool IsWaitingForRemoteMatch;
        public bool MatchResolved;
    }

    /// <summary>
    /// Núcleo completo do Modo PvP (Local Hotseat 2P, Arena Rankeada vs IA e Online Cliente-Servidor):
    /// gera arena tática simétrica com elevação/pontes, normaliza esquadrões e atualiza ranking ELO.
    /// </summary>
    public static class PvPSystem
    {
        public static WorldGrid3D BuildSymmetricPvPArena(int seed = 4040)
        {
            var grid = new WorldGrid3D(seed, PlanetBiome.Crystalline);
            grid.EnsureChunk(0, 0);
            grid.EnsureChunk(-1, 0);
            grid.EnsureChunk(0, -1);
            grid.EnsureChunk(-1, -1);

            for (int z = -6; z <= 6; z++)
            {
                for (int x = -6; x <= 6; x++)
                {
                    var cell = grid.GetTile(x, z);
                    cell.Structure = null;
                    cell.Crop = null;
                    cell.ResourceNode = ResourceNodeType.None;
                    cell.Ground = GroundType.CrystalFloor;
                    cell.Height = 1;

                    // Arena simétrica: colina central elevada (Altura 3) e degraus intermediários (Altura 2)
                    int distCenter = Math.Max(Math.Abs(x), Math.Abs(z));
                    if (distCenter <= 1)
                    {
                        cell.Height = 3;
                        cell.Ground = GroundType.Stone;
                    }
                    else if (distCenter == 2)
                    {
                        cell.Height = 2;
                        cell.Ground = GroundType.CrystalFloor;
                    }

                    // Fosso de água lateral no eixo X = 0 com pontes nos extremos Z = ±3
                    if (x == 0 && Math.Abs(z) >= 2 && Math.Abs(z) <= 4)
                    {
                        if (Math.Abs(z) == 3)
                        {
                            cell.Ground = GroundType.Water;
                            cell.Height = 0;
                            cell.Structure = new StructureOccupancy
                            {
                                Kind = StructureKind.Anchor,
                                BuildingId = "bridge",
                                OriginX = x,
                                OriginZ = z,
                                Width = 1,
                                Height = 1,
                                Solid = false,
                                OverridesGroundWalkable = true
                            };
                        }
                        else
                        {
                            cell.Ground = GroundType.Water;
                            cell.Height = 0;
                        }
                    }

                    // Pilares simétricos de cobertura
                    if (Math.Abs(x) == 3 && Math.Abs(z) == 2)
                    {
                        cell.Structure = new StructureOccupancy
                        {
                            Kind = StructureKind.Anchor,
                            BuildingId = "rock_pillar",
                            OriginX = x,
                            OriginZ = z,
                            Width = 1,
                            Height = 1,
                            Solid = true
                        };
                    }

                    grid.MarkDirty(x, z, true);
                }
            }

            return grid;
        }

        public static List<CombatUnitState> BuildPvPParticipants(
            IList<CombatUnitState> blueSourceSquad,
            IList<CombatUnitState> redSourceSquad,
            bool balancedLevel10,
            int opponentElo)
        {
            var participants = new List<CombatUnitState>();

            for (int i = 0; i < blueSourceSquad.Count; i++)
            {
                var u = CloneUnitForArena(blueSourceSquad[i], $"blue_{i + 1}", isTeam1: true, balancedLevel10);
                u.Position = new TileCoord(-4, -1 + i * 2);
                u.Facing = Facing4.East;
                participants.Add(u);
            }

            if (redSourceSquad != null && redSourceSquad.Count > 0)
            {
                for (int i = 0; i < redSourceSquad.Count; i++)
                {
                    var u = CloneUnitForArena(redSourceSquad[i], $"red_{i + 1}", isTeam1: false, balancedLevel10);
                    u.Position = new TileCoord(4, -1 + i * 2);
                    u.Facing = Facing4.West;
                    participants.Add(u);
                }
            }
            else
            {
                participants.AddRange(CreateRankedRivalSquad(balancedLevel10 ? 10 : Math.Max(1, blueSourceSquad[0].Level), opponentElo));
            }

            return participants;
        }

        public static CombatUnitState CloneUnitForArena(CombatUnitState src, string arenaUnitId, bool isTeam1, bool balancedLevel10)
        {
            int targetLevel = balancedLevel10 ? 10 : src.Level;
            var clone = new CombatUnitState
            {
                UnitId = arenaUnitId,
                Name = isTeam1 ? src.Name : $"[Rival] {src.Name}",
                IsPlayerTeam = isTeam1,
                ActiveJob = src.ActiveJob,
                SecondaryJob = src.SecondaryJob,
                EquippedPassiveId = src.EquippedPassiveId,
                Level = targetLevel,
                BaseMaxHp = src.BaseMaxHp,
                BaseMaxMp = src.BaseMaxMp,
                BaseAtk = src.BaseAtk,
                BaseMag = src.BaseMag,
                BaseDef = src.BaseDef,
                BaseSpeed = src.BaseSpeed,
                Strength = src.Strength,
                Intelligence = src.Intelligence,
                Dexterity = src.Dexterity,
                Stamina = src.Stamina,
                UnspentAttributePoints = src.UnspentAttributePoints,
                Resistances = (src.Resistances ?? new ElementalResistanceProfile()).Clone(),
                EquippedWeaponId = src.EquippedWeaponId,
                EquippedArmorId = src.EquippedArmorId,
                UnlockedSkillIds = new List<string>(src.UnlockedSkillIds),
                SkillRanks = src.SkillRanks != null
                    ? src.SkillRanks.ConvertAll(r => new SkillRankEntry { SkillId = r.SkillId, Rank = r.Rank, IsTranscended = r.IsTranscended })
                    : new List<SkillRankEntry>(),
                JobProgress = new List<JobProgressEntry>(src.JobProgress),
                BonusFlatAtk = src.BonusFlatAtk,
                BonusFlatMag = src.BonusFlatMag,
                BonusFlatDef = src.BonusFlatDef,
                BonusJump = src.BonusJump,
                AppliedArcanaPassiveClassId = src.AppliedArcanaPassiveClassId ?? "",
                AppliedArcanaPassiveAtk = src.AppliedArcanaPassiveAtk,
                AppliedArcanaPassiveMag = src.AppliedArcanaPassiveMag,
                AppliedArcanaPassiveDef = src.AppliedArcanaPassiveDef,
                AppliedArcanaPassiveJump = src.AppliedArcanaPassiveJump,
                AppliedArcanaPassiveObsAtk = src.AppliedArcanaPassiveObsAtk,
                AppliedArcanaPassiveObsMag = src.AppliedArcanaPassiveObsMag,
                AppliedArcanaPassiveObsDef = src.AppliedArcanaPassiveObsDef,
                AppliedArcanaPassiveObsJump = src.AppliedArcanaPassiveObsJump
            };
            if (!clone.UnlockedSkillIds.Contains("skill_basic_strike"))
                clone.UnlockedSkillIds.Add("skill_basic_strike");

            clone.CurrentHp = clone.MaxHp;
            clone.CurrentMp = clone.MaxMp;
            return clone;
        }

        public static List<CombatUnitState> CreateRankedRivalSquad(int level, int elo)
        {
            int bonus = Math.Max(0, (elo - 1000) / 50);
            var rivalVanguard = new CombatUnitState
            {
                UnitId = "red_1",
                Name = "Rival Vanguarda",
                IsPlayerTeam = false,
                ActiveJob = JobType.Vanguard,
                SecondaryJob = JobType.Colonist,
                Level = level,
                BaseMaxHp = 135 + bonus * 8,
                BaseMaxMp = 45,
                BaseAtk = 21 + bonus * 2,
                BaseMag = 12,
                BaseDef = 13 + bonus,
                BaseSpeed = 11,
                Position = new TileCoord(4, -1),
                Facing = Facing4.West,
                UnlockedSkillIds = new List<string> { "skill_basic_strike", "skill_shield_bash", "skill_aegis_guard" }
            };
            rivalVanguard.CurrentHp = rivalVanguard.MaxHp;
            rivalVanguard.CurrentMp = rivalVanguard.MaxMp;

            var rivalMage = new CombatUnitState
            {
                UnitId = "red_2",
                Name = "Rival Cronomante",
                IsPlayerTeam = false,
                ActiveJob = elo >= 1200 ? JobType.VoidChronomancer : JobType.BioMage,
                SecondaryJob = JobType.Colonist,
                Level = level,
                BaseMaxHp = 105 + bonus * 5,
                BaseMaxMp = 65,
                BaseAtk = 12,
                BaseMag = 23 + bonus * 2,
                BaseDef = 10,
                BaseSpeed = 12,
                Position = new TileCoord(4, 1),
                Facing = Facing4.West,
                UnlockedSkillIds = new List<string> { "skill_basic_strike", "skill_flare_burst", "skill_volt_chain" }
            };
            rivalMage.CurrentHp = rivalMage.MaxHp;
            rivalMage.CurrentMp = rivalMage.MaxMp;

            return new List<CombatUnitState> { rivalVanguard, rivalMage };
        }

        public static int UpdateEloAfterMatch(PvPRankingProfile profile, int opponentElo, bool won, int kFactor = 32)
        {
            double expected = 1.0 / (1.0 + Math.Pow(10.0, (opponentElo - profile.EloRating) / 400.0));
            double actual = won ? 1.0 : 0.0;
            int delta = (int)Math.Round(kFactor * (actual - expected));

            profile.EloRating = Math.Max(100, profile.EloRating + delta);
            if (won)
            {
                profile.Wins++;
                profile.WinStreak++;
            }
            else
            {
                profile.Losses++;
                profile.WinStreak = 0;
            }
            return delta;
        }
    }
}
