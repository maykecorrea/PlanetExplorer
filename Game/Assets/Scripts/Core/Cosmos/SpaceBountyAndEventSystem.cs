using System;
using System.Collections.Generic;

namespace PlanetDiscover.Core.Cosmos
{
    /// <summary>Categoria de contrato espacial (bounty) alinhada com os endpoints HTTP /api/space/bounties.</summary>
    public enum SpaceBountyKind
    {
        CorsairHunt = 0,
        DistressBeacon = 1,
        ConvoyIntercept = 2,
        AnomalyScan = 3
    }

    public enum SpaceBountyStatus
    {
        Available = 0,
        Accepted = 1,
        Completed = 2,
        Expired = 3
    }

    [Serializable]
    public sealed class SpaceBountyContract
    {
        public string BountyId = "";
        public SpaceBountyKind Kind;
        public string KindKey = "";
        public string TitlePt = "";
        public string TitleEn = "";
        public string DescriptionPt = "";
        public string DescriptionEn = "";
        public string SectorPlanetId = "";
        public string SectorNamePt = "";
        public string SectorNameEn = "";
        public int TargetCount = 1;
        public int CurrentProgress;
        public int RecommendedPilotLevel = 1;
        public int ChapterOrder = 1;
        public int SeedDayKey;
        public float TimeLimitSeconds = 420f;
        public float ElapsedSeconds;
        public int RewardSovereigns;
        public int RewardPilotXp;
        public int RewardCrystalDust;
        public string RewardBlueprintId = "";
        public SpaceBountyStatus Status = SpaceBountyStatus.Available;
    }

    public struct SpaceBountyReward
    {
        public bool Ok;
        public bool AlreadyClaimed;
        public string BountyId;
        public int SovereignsAwarded;
        public int PilotXpAwarded;
        public int CrystalDustAwarded;
        public string BlueprintIdAwarded;
        public string Message;
    }

    [Serializable]
    public sealed class SpaceSectorEventSpec
    {
        public string EventId = "";
        public string SectorPlanetId = "";
        public string TitlePt = "";
        public string TitleEn = "";
        public string DescriptionPt = "";
        public string DescriptionEn = "";
        public float SovereignBonusMultiplier = 1f;
        public float PilotXpBonusMultiplier = 1f;
        public bool HasIonTurbulence;
    }

    [Serializable]
    public sealed class SpaceBountyBoardState
    {
        public int SeedDayKey;
        public int ChapterOrder;
        public List<SpaceBountyContract> AvailableBounties = new List<SpaceBountyContract>();
        public List<SpaceBountyContract> ActiveBounties = new List<SpaceBountyContract>();
        public List<string> CompletedBountyIds = new List<string>();
        public List<string> ExpiredBountyIds = new List<string>();
        public int TotalBountiesCompleted;
        public int TotalSovereignsEarned;

        public void EnsureInitialized()
        {
            if (AvailableBounties == null) AvailableBounties = new List<SpaceBountyContract>();
            if (ActiveBounties == null) ActiveBounties = new List<SpaceBountyContract>();
            if (CompletedBountyIds == null) CompletedBountyIds = new List<string>();
            if (ExpiredBountyIds == null) ExpiredBountyIds = new List<string>();
        }

        public bool HasClaimed(string bountyId)
        {
            if (string.IsNullOrWhiteSpace(bountyId) || CompletedBountyIds == null) return false;
            for (int i = 0; i < CompletedBountyIds.Count; i++)
            {
                if (string.Equals(CompletedBountyIds[i], bountyId, StringComparison.OrdinalIgnoreCase))
                    return true;
            }
            return false;
        }
    }

    /// <summary>
    /// Catálogo determinístico, gerador diário por setor e máquina de estado serializável (zero UnityEngine)
    /// para contratos e eventos espaciais (Space Bounties) com blindagem anti-replay.
    /// </summary>
    public static class SpaceBountyAndEventSystem
    {
        public const int DefaultSectorBountyCount = 4;

        private struct SectorSlot
        {
            public string PlanetId;
            public string NamePt;
            public string NameEn;
            public int MinChapter;
        }

        private static readonly SectorSlot[] Sectors =
        {
            new SectorSlot { PlanetId = "planet_terra_verde", NamePt = "Perímetro de Terra Nova", NameEn = "Terra Nova Perimeter", MinChapter = 0 },
            new SectorSlot { PlanetId = "planet_khardun", NamePt = "Corredor de Khar-Dûn", NameEn = "Khar-Dun Corridor", MinChapter = 1 },
            new SectorSlot { PlanetId = "planet_oceania", NamePt = "Órbita de Oceania Prime", NameEn = "Oceania Prime Orbit", MinChapter = 2 },
            new SectorSlot { PlanetId = "planet_ferrum", NamePt = "Forja de Ferrum-IX", NameEn = "Ferrum-IX Forge", MinChapter = 3 },
            new SectorSlot { PlanetId = "planet_cristal", NamePt = "Nebulosa de Aetherion", NameEn = "Aetherion Nebula", MinChapter = 4 },
            new SectorSlot { PlanetId = "planet_duna", NamePt = "Dunas de Miragem", NameEn = "Mirage Dunes", MinChapter = 5 },
            new SectorSlot { PlanetId = "planet_vyr", NamePt = "Fronteira de Vyr", NameEn = "Vyr Frontier", MinChapter = 6 },
            new SectorSlot { PlanetId = "planet_fenda", NamePt = "Fenda dos Destroços", NameEn = "Debris Rift", MinChapter = 7 },
            new SectorSlot { PlanetId = "planet_eclipse", NamePt = "Faixa do Eclipse", NameEn = "Eclipse Belt", MinChapter = 8 },
            new SectorSlot { PlanetId = "planet_mar_nevoa", NamePt = "Mar de Névoa Ômega", NameEn = "Omega Mist Sea", MinChapter = 9 },
            new SectorSlot { PlanetId = "planet_anu_core", NamePt = "Coração de ANU", NameEn = "Heart of ANU", MinChapter = 10 }
        };

        private static readonly string[] RareBlueprints =
        {
            "bp_ship_wpn_heavy_torpedo",
            "bp_ship_arm_deflector_hull"
        };

        private static readonly string[] EpicBlueprints =
        {
            "bp_ship_wpn_rail_missiles",
            "bp_ship_mod_marshal_radar",
            "bp_ship_ai_aether_core_v2"
        };

        private static readonly string[] LegendaryBlueprints =
        {
            "bp_ship_wpn_nova_plasma_cannon",
            "bp_ship_shield_aegis_prism",
            "bp_ship_warp_tachyon_core",
            "bp_ship_ai_sovereign_singularity"
        };

        public static string GetKindKey(SpaceBountyKind kind)
        {
            switch (kind)
            {
                case SpaceBountyKind.CorsairHunt: return "corsair_hunt";
                case SpaceBountyKind.DistressBeacon: return "distress_beacon";
                case SpaceBountyKind.ConvoyIntercept: return "convoy_intercept";
                case SpaceBountyKind.AnomalyScan: return "anomaly_scan";
                default: return "corsair_hunt";
            }
        }

        public static bool TryParseKindKey(string key, out SpaceBountyKind kind)
        {
            switch ((key ?? "").Trim().ToLowerInvariant())
            {
                case "corsair_hunt":
                    kind = SpaceBountyKind.CorsairHunt;
                    return true;
                case "distress_beacon":
                    kind = SpaceBountyKind.DistressBeacon;
                    return true;
                case "convoy_intercept":
                    kind = SpaceBountyKind.ConvoyIntercept;
                    return true;
                case "anomaly_scan":
                    kind = SpaceBountyKind.AnomalyScan;
                    return true;
                default:
                    kind = SpaceBountyKind.CorsairHunt;
                    return false;
            }
        }

        public static string GetKindLabel(SpaceBountyKind kind, bool pt = true)
        {
            switch (kind)
            {
                case SpaceBountyKind.CorsairHunt:
                    return pt ? "Caça a Corsários" : "Corsair Hunt";
                case SpaceBountyKind.DistressBeacon:
                    return pt ? "Sinal de Socorro" : "Distress Beacon";
                case SpaceBountyKind.ConvoyIntercept:
                    return pt ? "Interceptação de Comboio" : "Convoy Intercept";
                case SpaceBountyKind.AnomalyScan:
                    return pt ? "Varredura de Anomalia" : "Anomaly Scan";
                default:
                    return pt ? "Contrato Espacial" : "Space Bounty";
            }
        }

        public static int ComputeDayKeyUtc(DateTime utcNow)
        {
            DateTime utc = utcNow.Kind == DateTimeKind.Utc ? utcNow : utcNow.ToUniversalTime();
            return utc.Year * 10000 + utc.Month * 100 + utc.Day;
        }

        /// <summary>Formata um <c>seedDayKey</c> compacto (<c>YYYYMMDD</c>) como ISO UTC (<c>YYYY-MM-DD</c>).</summary>
        public static string FormatDayKeyIso(int seedDayKey)
        {
            int day = seedDayKey == 0 ? 20260101 : Math.Abs(seedDayKey);
            int year = day / 10000;
            int month = (day / 100) % 100;
            int dom = day % 100;
            if (year < 1970 || year > 9999 || month < 1 || month > 12 || dom < 1 || dom > 31)
                return "2026-01-01";
            return $"{year:D4}-{month:D2}-{dom:D2}";
        }

        /// <summary>Converte string ISO (<c>YYYY-MM-DD</c>, timestamp ISO ou <c>YYYYMMDD</c>) para <c>seedDayKey</c> inteiro.</summary>
        public static int ParseDayKeyFromIso(string iso)
        {
            if (string.IsNullOrWhiteSpace(iso)) return 0;
            string s = iso.Trim();
            if (s.Length >= 10 && s[4] == '-' && s[7] == '-')
            {
                if (int.TryParse(s.Substring(0, 4), out int y)
                    && int.TryParse(s.Substring(5, 2), out int m)
                    && int.TryParse(s.Substring(8, 2), out int d)
                    && y >= 1970 && y <= 9999 && m >= 1 && m <= 12 && d >= 1 && d <= 31)
                {
                    return y * 10000 + m * 100 + d;
                }
            }
            if (s.Length == 8 && int.TryParse(s, out int compact))
            {
                int y = compact / 10000;
                int m = (compact / 100) % 100;
                int d = compact % 100;
                if (y >= 1970 && y <= 9999 && m >= 1 && m <= 12 && d >= 1 && d <= 31)
                    return compact;
            }
            return 0;
        }

        /// <summary>
        /// Gera de forma determinística 4 contratos espaciais balanceados (um de cada <see cref="SpaceBountyKind"/>)
        /// para o nível de piloto, capítulo e chave do dia informados.
        /// </summary>
        public static List<SpaceBountyContract> GenerateSectorBounties(int pilotLevel, int chapterOrder, int seedDayKey)
        {
            int lvl = Math.Max(1, Math.Min(120, pilotLevel));
            int ch = Math.Max(0, Math.Min(11, chapterOrder));
            int day = seedDayKey == 0 ? 20260101 : Math.Abs(seedDayKey);

            var sector = Sectors[ch % Sectors.Length];
            var list = new List<SpaceBountyContract>(DefaultSectorBountyCount);
            SpaceBountyKind[] kinds =
            {
                SpaceBountyKind.CorsairHunt,
                SpaceBountyKind.DistressBeacon,
                SpaceBountyKind.ConvoyIntercept,
                SpaceBountyKind.AnomalyScan
            };

            for (int i = 0; i < kinds.Length; i++)
            {
                var kind = kinds[i];
                uint h = StableHash((uint)day, (uint)(ch * 97 + i * 31), (uint)(lvl * 13 + (int)kind * 7));
                list.Add(BuildContract(kind, i, lvl, ch, day, h, sector));
            }

            return list;
        }

        public static void RefreshBoardIfNeeded(SpaceBountyBoardState state, int pilotLevel, int chapterOrder, int seedDayKey)
        {
            if (state == null) return;
            state.EnsureInitialized();
            int ch = Math.Max(0, Math.Min(11, chapterOrder));
            int day = seedDayKey == 0 ? 20260101 : Math.Abs(seedDayKey);

            if (state.SeedDayKey == day && state.ChapterOrder == ch && state.AvailableBounties.Count > 0)
                return;

            var generated = GenerateSectorBounties(pilotLevel, ch, day);
            state.SeedDayKey = day;
            state.ChapterOrder = ch;
            state.AvailableBounties.Clear();

            for (int i = 0; i < generated.Count; i++)
            {
                var c = generated[i];
                if (state.HasClaimed(c.BountyId))
                {
                    c.Status = SpaceBountyStatus.Completed;
                }
                else if (IsInList(state.ActiveBounties, c.BountyId))
                {
                    c.Status = SpaceBountyStatus.Accepted;
                    continue;
                }
                else if (state.ExpiredBountyIds.Contains(c.BountyId))
                {
                    c.Status = SpaceBountyStatus.Expired;
                }
                state.AvailableBounties.Add(c);
            }
        }

        public static bool AcceptBounty(SpaceBountyBoardState state, string bountyId, out string reason)
        {
            reason = "";
            if (state == null || string.IsNullOrWhiteSpace(bountyId))
            {
                reason = "Contrato inválido.";
                return false;
            }
            state.EnsureInitialized();

            if (state.HasClaimed(bountyId))
            {
                reason = "Contrato já concluído anteriormente.";
                return false;
            }
            if (IsInList(state.ActiveBounties, bountyId))
            {
                reason = "Contrato já está ativo.";
                return false;
            }

            int idx = FindIndex(state.AvailableBounties, bountyId);
            if (idx < 0)
            {
                reason = "Contrato não encontrado no quadro do setor.";
                return false;
            }

            var contract = state.AvailableBounties[idx];
            if (contract.Status == SpaceBountyStatus.Expired)
            {
                reason = "Contrato expirado.";
                return false;
            }

            contract.Status = SpaceBountyStatus.Accepted;
            contract.ElapsedSeconds = 0f;
            state.AvailableBounties.RemoveAt(idx);
            state.ActiveBounties.Add(contract);
            return true;
        }

        public static bool AcceptBounty(SpaceBountyBoardState state, SpaceBountyContract contract, out string reason)
        {
            reason = "";
            if (state == null || contract == null || string.IsNullOrWhiteSpace(contract.BountyId))
            {
                reason = "Contrato inválido.";
                return false;
            }
            state.EnsureInitialized();

            if (state.HasClaimed(contract.BountyId))
            {
                reason = "Contrato já concluído anteriormente.";
                return false;
            }
            if (IsInList(state.ActiveBounties, contract.BountyId))
            {
                reason = "Contrato já está ativo.";
                return false;
            }
            if (contract.Status == SpaceBountyStatus.Expired)
            {
                reason = "Contrato expirado.";
                return false;
            }

            int availIdx = FindIndex(state.AvailableBounties, contract.BountyId);
            if (availIdx >= 0) state.AvailableBounties.RemoveAt(availIdx);

            contract.Status = SpaceBountyStatus.Accepted;
            contract.ElapsedSeconds = 0f;
            state.ActiveBounties.Add(contract);
            return true;
        }

        public static bool ReportProgress(SpaceBountyBoardState state, string bountyId, int delta, out SpaceBountyContract updated)
        {
            updated = null;
            if (state == null || string.IsNullOrWhiteSpace(bountyId) || delta <= 0)
                return false;
            state.EnsureInitialized();

            if (state.HasClaimed(bountyId))
                return false;

            int idx = FindIndex(state.ActiveBounties, bountyId);
            if (idx < 0)
                return false;

            var c = state.ActiveBounties[idx];
            if (c.Status != SpaceBountyStatus.Accepted)
                return false;

            int target = Math.Max(1, c.TargetCount);
            c.CurrentProgress = Math.Min(target, c.CurrentProgress + delta);
            updated = c;
            return true;
        }

        /// <summary>
        /// Finaliza um contrato ativo e calcula recompensas com guarda anti-replay:
        /// cada <c>bountyId</c> só paga uma única vez por <see cref="SpaceBountyBoardState"/>.
        /// </summary>
        public static SpaceBountyReward CompleteBounty(
            SpaceBountyBoardState state,
            string bountyId,
            bool requireTargetReached = true)
        {
            if (state == null || string.IsNullOrWhiteSpace(bountyId))
                return new SpaceBountyReward { Ok = false, Message = "Contrato inválido." };

            state.EnsureInitialized();
            if (state.HasClaimed(bountyId))
            {
                return new SpaceBountyReward
                {
                    Ok = false,
                    AlreadyClaimed = true,
                    BountyId = bountyId,
                    Message = "Recompensa deste contrato já foi resgatada."
                };
            }

            int idx = FindIndex(state.ActiveBounties, bountyId);
            if (idx < 0)
            {
                return new SpaceBountyReward
                {
                    Ok = false,
                    BountyId = bountyId,
                    Message = "Contrato não está ativo."
                };
            }

            var c = state.ActiveBounties[idx];
            if (c.Status == SpaceBountyStatus.Expired)
            {
                return new SpaceBountyReward
                {
                    Ok = false,
                    BountyId = bountyId,
                    Message = "Contrato expirado."
                };
            }

            if (requireTargetReached && c.CurrentProgress < Math.Max(1, c.TargetCount))
            {
                return new SpaceBountyReward
                {
                    Ok = false,
                    BountyId = bountyId,
                    Message = $"Objetivo incompleto ({c.CurrentProgress}/{Math.Max(1, c.TargetCount)})."
                };
            }

            c.CurrentProgress = Math.Max(1, c.TargetCount);
            c.Status = SpaceBountyStatus.Completed;
            state.ActiveBounties.RemoveAt(idx);
            state.CompletedBountyIds.Add(c.BountyId);
            state.TotalBountiesCompleted++;
            state.TotalSovereignsEarned += Math.Max(0, c.RewardSovereigns);

            return new SpaceBountyReward
            {
                Ok = true,
                AlreadyClaimed = false,
                BountyId = c.BountyId,
                SovereignsAwarded = Math.Max(0, c.RewardSovereigns),
                PilotXpAwarded = Math.Max(0, c.RewardPilotXp),
                CrystalDustAwarded = Math.Max(0, c.RewardCrystalDust),
                BlueprintIdAwarded = c.RewardBlueprintId ?? "",
                Message = $"Contrato concluído: {c.TitlePt} (+{c.RewardSovereigns} SOB)."
            };
        }

        public static int FailExpiredBounties(SpaceBountyBoardState state, float deltaSeconds = 0f)
        {
            if (state == null) return 0;
            state.EnsureInitialized();
            float dt = (float.IsNaN(deltaSeconds) || float.IsInfinity(deltaSeconds) || deltaSeconds < 0f) ? 0f : deltaSeconds;

            int expiredCount = 0;
            for (int i = state.ActiveBounties.Count - 1; i >= 0; i--)
            {
                var c = state.ActiveBounties[i];
                if (c == null)
                {
                    state.ActiveBounties.RemoveAt(i);
                    continue;
                }

                c.ElapsedSeconds += dt;
                if (c.TimeLimitSeconds > 0f && c.ElapsedSeconds >= c.TimeLimitSeconds)
                {
                    c.Status = SpaceBountyStatus.Expired;
                    if (!state.ExpiredBountyIds.Contains(c.BountyId))
                        state.ExpiredBountyIds.Add(c.BountyId);
                    state.ActiveBounties.RemoveAt(i);
                    expiredCount++;
                }
            }
            return expiredCount;
        }

        public static SpaceSectorEventSpec GetActiveSectorEvent(int chapterOrder, int seedDayKey)
        {
            int ch = Math.Max(0, Math.Min(11, chapterOrder));
            int day = seedDayKey == 0 ? 20260101 : Math.Abs(seedDayKey);
            var sector = Sectors[ch % Sectors.Length];
            uint h = StableHash((uint)day, (uint)(ch * 131), 0xA11CE5u);
            int mode = (int)((h >> 8) % 3u);

            if (mode == 0)
            {
                return new SpaceSectorEventSpec
                {
                    EventId = $"evt_gold_lane_{day}_{sector.PlanetId}",
                    SectorPlanetId = sector.PlanetId,
                    TitlePt = "Rota Dourada da Aliança",
                    TitleEn = "Alliance Golden Lane",
                    DescriptionPt = $"Comboios protegidos em {sector.NamePt}: +20% Soberanos em contratos espaciais.",
                    DescriptionEn = $"Protected convoys in {sector.NameEn}: +20% Sovereigns on space bounties.",
                    SovereignBonusMultiplier = 1.20f,
                    PilotXpBonusMultiplier = 1.0f,
                    HasIonTurbulence = false
                };
            }
            if (mode == 1)
            {
                return new SpaceSectorEventSpec
                {
                    EventId = $"evt_ion_front_{day}_{sector.PlanetId}",
                    SectorPlanetId = sector.PlanetId,
                    TitlePt = "Frente de Tempestade Iônica",
                    TitleEn = "Ionic Storm Front",
                    DescriptionPt = $"Interferência orbital em {sector.NamePt}: +25% XP de Piloto por abates.",
                    DescriptionEn = $"Orbital interference in {sector.NameEn}: +25% Pilot XP per kill.",
                    SovereignBonusMultiplier = 1.0f,
                    PilotXpBonusMultiplier = 1.25f,
                    HasIonTurbulence = true
                };
            }
            return new SpaceSectorEventSpec
            {
                EventId = $"evt_scout_sweep_{day}_{sector.PlanetId}",
                SectorPlanetId = sector.PlanetId,
                TitlePt = "Alerta de Batedores Arconte",
                TitleEn = "Archon Scout Alert",
                DescriptionPt = $"Patrulhas reforçadas em {sector.NamePt}: +15% Soberanos e +15% XP.",
                DescriptionEn = $"Reinforced patrols in {sector.NameEn}: +15% Sovereigns and +15% XP.",
                SovereignBonusMultiplier = 1.15f,
                PilotXpBonusMultiplier = 1.15f,
                HasIonTurbulence = false
            };
        }

        private static SpaceBountyContract BuildContract(
            SpaceBountyKind kind,
            int slotIndex,
            int pilotLevel,
            int chapterOrder,
            int seedDayKey,
            uint hash,
            SectorSlot sector)
        {
            string kindKey = GetKindKey(kind);
            string bountyId = $"bounty_{seedDayKey}_ch{chapterOrder}_{kindKey}_{slotIndex}";

            float scale = 1f + (pilotLevel - 1) * 0.08f + Math.Max(0, chapterOrder - 1) * 0.18f;
            int baseSob = 320;
            int baseXp = 140;
            int baseDust = 18;
            int targetCount = 3;
            float timeLimit = 420f;
            string titlePt;
            string titleEn;
            string descPt;
            string descEn;
            string blueprintId = "";

            switch (kind)
            {
                case SpaceBountyKind.CorsairHunt:
                    targetCount = 6 + chapterOrder / 3;
                    baseSob = 420;
                    baseXp = 180;
                    baseDust = 22;
                    timeLimit = 480f;
                    titlePt = $"Caça a Corsários · {sector.NamePt}";
                    titleEn = $"Corsair Hunt · {sector.NameEn}";
                    descPt = $"Elimine {targetCount} caças corsários patrulhando {sector.NamePt}.";
                    descEn = $"Destroy {targetCount} corsair raiders patrolling {sector.NameEn}.";
                    break;

                case SpaceBountyKind.DistressBeacon:
                    targetCount = 4 + chapterOrder / 3;
                    baseSob = 360;
                    baseXp = 165;
                    baseDust = 26;
                    timeLimit = 360f;
                    titlePt = $"Sinal de Socorro · {sector.NamePt}";
                    titleEn = $"Distress Beacon · {sector.NameEn}";
                    descPt = $"Responda ao pedido de socorro e abata {targetCount} invasores em {sector.NamePt}.";
                    descEn = $"Answer the distress call and defeat {targetCount} raiders in {sector.NameEn}.";
                    break;

                case SpaceBountyKind.ConvoyIntercept:
                    targetCount = 5 + chapterOrder / 3;
                    baseSob = 540;
                    baseXp = 220;
                    baseDust = 34;
                    timeLimit = 450f;
                    titlePt = $"Interceptar Comboio · {sector.NamePt}";
                    titleEn = $"Convoy Intercept · {sector.NameEn}";
                    descPt = $"Intercepte {targetCount} naves de carga Arconte cruzando {sector.NamePt}.";
                    descEn = $"Intercept {targetCount} Archon cargo ships crossing {sector.NameEn}.";
                    // Chance de blueprint reduzida em 59% (100% * 0.41 = 41%); salt distinto evita correlação com AnomalyScan e com a escolha do item.
                    uint convoyBpHash = StableHash(hash, 0xC04707u, (uint)slotIndex);
                    blueprintId = PickOptionalBlueprint(chapterOrder, hash, guaranteed: (convoyBpHash % 100u) < 41u);
                    break;

                default: // AnomalyScan
                    targetCount = 3 + chapterOrder / 3;
                    baseSob = 390;
                    baseXp = 195;
                    baseDust = 40;
                    timeLimit = 540f;
                    titlePt = $"Varredura de Anomalia · {sector.NamePt}";
                    titleEn = $"Anomaly Scan · {sector.NameEn}";
                    descPt = $"Conclua {targetCount} varreduras de leitura dimensional em {sector.NamePt}.";
                    descEn = $"Complete {targetCount} dimensional anomaly scans in {sector.NameEn}.";
                    // Chance de blueprint reduzida em 59% (33,33% * 0.41 = 13,67% -> 13,7%).
                    blueprintId = PickOptionalBlueprint(chapterOrder, hash, guaranteed: (hash % 1000u) < 137u);
                    break;
            }

            return new SpaceBountyContract
            {
                BountyId = bountyId,
                Kind = kind,
                KindKey = kindKey,
                TitlePt = titlePt,
                TitleEn = titleEn,
                DescriptionPt = descPt,
                DescriptionEn = descEn,
                SectorPlanetId = sector.PlanetId,
                SectorNamePt = sector.NamePt,
                SectorNameEn = sector.NameEn,
                TargetCount = targetCount,
                CurrentProgress = 0,
                RecommendedPilotLevel = pilotLevel,
                ChapterOrder = chapterOrder,
                SeedDayKey = seedDayKey,
                TimeLimitSeconds = timeLimit,
                ElapsedSeconds = 0f,
                RewardSovereigns = (int)Math.Round(baseSob * scale),
                RewardPilotXp = (int)Math.Round(baseXp * scale),
                RewardCrystalDust = (int)Math.Round(baseDust * (1f + (chapterOrder - 1) * 0.14f)),
                RewardBlueprintId = blueprintId,
                Status = SpaceBountyStatus.Available
            };
        }

        private static string PickOptionalBlueprint(int chapterOrder, uint hash, bool guaranteed)
        {
            if (!guaranteed) return "";
            if (chapterOrder >= 8)
                return LegendaryBlueprints[(int)(hash % (uint)LegendaryBlueprints.Length)];
            if (chapterOrder >= 4)
                return EpicBlueprints[(int)(hash % (uint)EpicBlueprints.Length)];
            return RareBlueprints[(int)(hash % (uint)RareBlueprints.Length)];
        }

        private static List<SectorSlot> GetEligibleSectors(int chapterOrder)
        {
            var eligible = new List<SectorSlot>();
            for (int i = 0; i < Sectors.Length; i++)
            {
                if (Sectors[i].MinChapter <= chapterOrder)
                    eligible.Add(Sectors[i]);
            }
            if (eligible.Count == 0)
                eligible.Add(Sectors[0]);
            return eligible;
        }

        private static uint StableHash(uint a, uint b, uint c)
        {
            unchecked
            {
                uint h = 2166136261u;
                h = (h ^ a) * 16777619u;
                h = (h ^ b) * 16777619u;
                h = (h ^ c) * 16777619u;
                h ^= h >> 16;
                h *= 0x85ebca6bu;
                h ^= h >> 13;
                h *= 0xc2b2ae35u;
                h ^= h >> 16;
                return h;
            }
        }

        private static int FindIndex(List<SpaceBountyContract> list, string bountyId)
        {
            if (list == null || string.IsNullOrWhiteSpace(bountyId)) return -1;
            for (int i = 0; i < list.Count; i++)
            {
                if (list[i] != null && string.Equals(list[i].BountyId, bountyId, StringComparison.OrdinalIgnoreCase))
                    return i;
            }
            return -1;
        }

        private static bool IsInList(List<SpaceBountyContract> list, string bountyId)
        {
            return FindIndex(list, bountyId) >= 0;
        }

        public static SpaceBountyContract CloneContract(SpaceBountyContract src)
        {
            if (src == null) return null;
            return new SpaceBountyContract
            {
                BountyId = src.BountyId ?? "",
                Kind = src.Kind,
                KindKey = src.KindKey ?? "",
                TitlePt = src.TitlePt ?? "",
                TitleEn = src.TitleEn ?? "",
                DescriptionPt = src.DescriptionPt ?? "",
                DescriptionEn = src.DescriptionEn ?? "",
                SectorPlanetId = src.SectorPlanetId ?? "",
                SectorNamePt = src.SectorNamePt ?? "",
                SectorNameEn = src.SectorNameEn ?? "",
                TargetCount = src.TargetCount,
                CurrentProgress = src.CurrentProgress,
                RecommendedPilotLevel = src.RecommendedPilotLevel,
                ChapterOrder = src.ChapterOrder,
                SeedDayKey = src.SeedDayKey,
                TimeLimitSeconds = src.TimeLimitSeconds,
                ElapsedSeconds = src.ElapsedSeconds,
                RewardSovereigns = src.RewardSovereigns,
                RewardPilotXp = src.RewardPilotXp,
                RewardCrystalDust = src.RewardCrystalDust,
                RewardBlueprintId = src.RewardBlueprintId ?? "",
                Status = src.Status
            };
        }

        /// <summary>
        /// Sincroniza (deep-copy) o estado ativo de contratos espaciais para o estado persistido em sessão (<c>_session.SpaceBounties</c>).
        /// </summary>
        public static void SyncToSession(SpaceBountyBoardState source, SpaceBountyBoardState sessionTarget)
        {
            if (source == null || sessionTarget == null || ReferenceEquals(source, sessionTarget)) return;
            source.EnsureInitialized();
            sessionTarget.EnsureInitialized();

            sessionTarget.SeedDayKey = source.SeedDayKey;
            sessionTarget.ChapterOrder = source.ChapterOrder;
            sessionTarget.TotalBountiesCompleted = source.TotalBountiesCompleted;
            sessionTarget.TotalSovereignsEarned = source.TotalSovereignsEarned;

            sessionTarget.AvailableBounties.Clear();
            for (int i = 0; i < source.AvailableBounties.Count; i++)
            {
                var copy = CloneContract(source.AvailableBounties[i]);
                if (copy != null) sessionTarget.AvailableBounties.Add(copy);
            }

            sessionTarget.ActiveBounties.Clear();
            for (int i = 0; i < source.ActiveBounties.Count; i++)
            {
                var copy = CloneContract(source.ActiveBounties[i]);
                if (copy != null) sessionTarget.ActiveBounties.Add(copy);
            }

            sessionTarget.CompletedBountyIds.Clear();
            sessionTarget.CompletedBountyIds.AddRange(source.CompletedBountyIds);

            sessionTarget.ExpiredBountyIds.Clear();
            sessionTarget.ExpiredBountyIds.AddRange(source.ExpiredBountyIds);
        }

        /// <summary>
        /// Carrega uma cópia independente do estado de contratos persistido em <c>_session.SpaceBounties</c> (ou cria um novo estado vazio se nulo).
        /// </summary>
        public static SpaceBountyBoardState LoadFromSession(SpaceBountyBoardState sessionState)
        {
            var copy = new SpaceBountyBoardState();
            copy.EnsureInitialized();
            if (sessionState != null)
                SyncToSession(sessionState, copy);
            return copy;
        }
    }
}
