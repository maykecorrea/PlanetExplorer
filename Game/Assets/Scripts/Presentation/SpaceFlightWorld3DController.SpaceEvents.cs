using System;
using System.Collections.Generic;
using PlanetDiscover.Backend;
using PlanetDiscover.Core;
using PlanetDiscover.Core.Combat;
using PlanetDiscover.Core.Cosmos;
using PlanetDiscover.Core.Items;
using PlanetDiscover.Core.Localization;
using PlanetDiscover.Presentation.Audio;
using PlanetDiscover.Presentation.UI;
using UnityEngine;
using UnityEngine.Rendering;

namespace PlanetDiscover.Presentation
{
    /// <summary>Marcador espacial de contrato/evento ativo para telemetria no Radar e no HUD.</summary>
    public sealed class SpaceEventWorldMarker
    {
        public string BountyId = "";
        public SpaceBountyKind Kind;
        public string LabelPt = "";
        public string LabelEn = "";
        public Vector3 LocalPos;
        public string AnchorBodyId = "";
        public Vector3 AnchorOffsetLocal;
        public float InteractionRadius = 90f;
        public bool IsObjectiveMarker = true;
        public bool IsCompleted;
        public GameObject VisualGo;
        public Material OwnedMat;
        public Transform HaloTransform;
        public Transform PingRingTransform;
        public Material PingRingMat;
        public Light NavLight;
        public readonly List<Material> StrobeMats = new List<Material>(2);
        public readonly List<Material> OwnedMaterials = new List<Material>(8);
        public Color AccentColor = Color.white;
        public float PhaseOffset;
        public float BasePingScale = 9f;
        public float BaseLightIntensity = 18f;

        public string GetLocalizedLabel(GameLanguage lang)
        {
            return LocalizationCatalog.T(LabelPt, LabelEn, lang);
        }
    }

    /// <summary>
    /// Execução 3D e sincronização offline-safe dos 4 tipos de Contratos/Eventos Espaciais
    /// (`CorsairHunt`, `DistressBeacon`, `ConvoyIntercept`, `AnomalyScan`) em espaço aberto.
    /// Utiliza props PBR reais de `Models/SpaceProps/` com halo Fresnel, luzes de navegação e anel de ping
    /// (0 Rigidbody, 0 MeshCollider, 0 primitivas cúbicas).
    /// </summary>
    public sealed partial class SpaceFlightWorld3DController
    {
        private const string SpaceBountyBeaconDefaultPath = "Models/SpaceProps/space_target_planet_beacon";
        private const string SpaceBountyDistressBeaconPath = "Models/SpaceProps/space_colony_beacon";
        private const string SpaceBountyConvoyPylonPath = "Models/SpaceProps/space_starmap_route_pylon";
        private const string SpaceBountyAnomalyEmitterPath = "Models/SpaceProps/space_crystal_mist_emitter";
        private const string SpaceBountyAnomalyFallbackPath = "Models/SpaceProps/space_skill_field_emitter";
        private const string SpaceBountyHaloRingPath = "Models/SpaceProps/space_starmap_warp_ring";

        public SpaceBountyBoardState ActiveBountyBoard { get; private set; } = new SpaceBountyBoardState();
        public SpaceSectorEventSpec ActiveSectorEvent { get; private set; }
        public IReadOnlyList<SpaceEventWorldMarker> ActiveSpaceEventMarkers => _spaceEventMarkers;

        public event Action OnSpaceBountiesChanged;

        private readonly List<SpaceEventWorldMarker> _spaceEventMarkers = new List<SpaceEventWorldMarker>(8);
        private readonly Dictionary<string, List<EnemyGuardShip>> _bountySpawnedGuards =
            new Dictionary<string, List<EnemyGuardShip>>(StringComparer.OrdinalIgnoreCase);
        private readonly List<EnemyGuardShip> _pendingBountyGuardCleanup = new List<EnemyGuardShip>(16);
        private Transform _spaceEventsRoot;
        private SpaceMissionsApiClient _spaceMissionsApi;
        private bool _bountiesInitialized;
        private float _bountyExpiryTickAccum;
        private float _spaceEventAnimClock;
        private string _bountySyncCampaignId = "";
        private int _bountySyncEpoch;

        private static string PickSpaceEvent7(
            GameLanguage lang,
            string br,
            string pt,
            string en,
            string fr,
            string al,
            string ch,
            string ar)
        {
            switch (lang)
            {
                case GameLanguage.BR: return br;
                case GameLanguage.PT: return pt;
                case GameLanguage.EN: return en;
                case GameLanguage.FR: return fr;
                case GameLanguage.AL: return al;
                case GameLanguage.CH: return ch;
                case GameLanguage.AR: return ar;
                default: return br;
            }
        }

        private static string FormatBountyKindLabel7(SpaceBountyKind kind, GameLanguage lang)
        {
            switch (kind)
            {
                case SpaceBountyKind.CorsairHunt:
                    return PickSpaceEvent7(lang,
                        "Caça a Corsários", "Caça a Corsários", "Corsair Hunt",
                        "Chasse aux Corsaires", "Korsarenjagd", "海盗猎杀", "مطاردة القراصنة");
                case SpaceBountyKind.DistressBeacon:
                    return PickSpaceEvent7(lang,
                        "Sinal de Socorro", "Sinal de Socorro", "Distress Beacon",
                        "Balise de Détresse", "Notsignal", "求救信标", "منارة الاستغاثة");
                case SpaceBountyKind.ConvoyIntercept:
                    return PickSpaceEvent7(lang,
                        "Interceptação de Comboio", "Interceptação de Comboio", "Convoy Intercept",
                        "Interception de Convoi", "Konvoi-Abfang", "护航舰队拦截", "اعتراض القافلة");
                case SpaceBountyKind.AnomalyScan:
                    return PickSpaceEvent7(lang,
                        "Varredura de Anomalia", "Varredura de Anomalia", "Anomaly Scan",
                        "Analyse d'Anomalie", "Anomalie-Scan", "异常扫描", "مسح الشذوذ");
                default:
                    return PickSpaceEvent7(lang,
                        "Contrato Espacial", "Contrato Espacial", "Space Contract",
                        "Contrat Spatial", "Weltraumauftrag", "太空悬赏", "عقد فضائي");
            }
        }

        private static string FormatBountyTitleLocalized(SpaceBountyContract c, GameLanguage lang)
        {
            if (c == null) return FormatBountyKindLabel7(SpaceBountyKind.CorsairHunt, lang);
            if (LocalizationCatalog.IsPortuguese(lang))
                return !string.IsNullOrWhiteSpace(c.TitlePt) ? c.TitlePt : FormatBountyKindLabel7(c.Kind, lang);
            if (lang == GameLanguage.EN)
                return !string.IsNullOrWhiteSpace(c.TitleEn) ? c.TitleEn : FormatBountyKindLabel7(c.Kind, lang);
            string kindLabel = FormatBountyKindLabel7(c.Kind, lang);
            string sectorName = !string.IsNullOrWhiteSpace(c.SectorNameEn) ? c.SectorNameEn : c.SectorNamePt;
            return string.IsNullOrWhiteSpace(sectorName) ? kindLabel : $"{kindLabel} · {sectorName}";
        }

        private static string ResolveCanonicalSectorName(string planetId, string fallbackName, bool wantPortuguese)
        {
            string id = (planetId ?? "").Trim().ToLowerInvariant();
            switch (id)
            {
                case "planet_terra_verde": return wantPortuguese ? "Perímetro de Terra Nova" : "Terra Nova Perimeter";
                case "planet_khardun":     return wantPortuguese ? "Corredor de Khar-Dûn" : "Khar-Dun Corridor";
                case "planet_oceania":     return wantPortuguese ? "Órbita de Oceania Prime" : "Oceania Prime Orbit";
                case "planet_ferrum":      return wantPortuguese ? "Forja de Ferrum-IX" : "Ferrum-IX Forge";
                case "planet_cristal":     return wantPortuguese ? "Nebulosa de Aetherion" : "Aetherion Nebula";
                case "planet_duna":        return wantPortuguese ? "Dunas de Miragem" : "Mirage Dunes";
                case "planet_vyr":         return wantPortuguese ? "Fronteira de Vyr" : "Vyr Frontier";
                case "planet_fenda":       return wantPortuguese ? "Fenda dos Destroços" : "Debris Rift";
                case "planet_eclipse":     return wantPortuguese ? "Faixa do Eclipse" : "Eclipse Belt";
                case "planet_mar_nevoa":   return wantPortuguese ? "Mar de Névoa Ômega" : "Omega Mist Sea";
                case "planet_anu_core":    return wantPortuguese ? "Coração de ANU" : "Heart of ANU";
                case "planet_porto_livre": return wantPortuguese ? "Porto Livre de ANU" : "Free Port of ANU";
            }
            if (StarMapAtlasRules.TryGetCampaignWaypoint(planetId, out var wp))
                return wantPortuguese ? wp.DisplayNamePt : wp.DisplayNameEn;
            return fallbackName ?? "";
        }

        private static string ResolveBlueprintDisplayName(string bpId, GameLanguage lang)
        {
            if (string.IsNullOrWhiteSpace(bpId)) return "";
            var bpDef = ItemCatalog.Get(bpId) ?? ItemCatalog.Get(bpId.Trim().ToLowerInvariant());
            if (bpDef != null)
            {
                string localized = FarmInventoryLocalization.GetLocalizedItemName(bpDef, lang);
                if (!string.IsNullOrWhiteSpace(localized))
                    return localized;
                if (!string.IsNullOrWhiteSpace(bpDef.Name))
                    return bpDef.Name;
            }
            var recipe = ShipForgeBlueprintSystem.GetRecipeByBlueprintId(bpId);
            if (recipe != null && !string.IsNullOrWhiteSpace(recipe.ItemId))
            {
                var outDef = ItemCatalog.Get(recipe.ItemId);
                if (outDef != null && !string.IsNullOrWhiteSpace(outDef.Name))
                    return outDef.Name;
            }
            return bpId;
        }

        private SpaceMissionsApiClient EnsureSpaceMissionsApiClient()
        {
            string baseUrl = VpsAccountBackend.ActiveBackend != null
                ? VpsAccountBackend.ActiveBackend.ActiveApiBaseUrl
                : BackendEndpointConfig.ResolveApiBaseUrl();
            if (_spaceMissionsApi == null || (!string.IsNullOrWhiteSpace(baseUrl)
                && !string.Equals(_spaceMissionsApi.BaseUrl, baseUrl.Trim().TrimEnd('/'), StringComparison.OrdinalIgnoreCase)))
            {
                _spaceMissionsApi = new SpaceMissionsApiClient(baseUrl);
            }
            return _spaceMissionsApi;
        }

        private string ResolveSpaceApiAccountId()
        {
            if (VpsAccountBackend.ActiveBackend != null && !string.IsNullOrWhiteSpace(VpsAccountBackend.ActiveBackend.ActiveRemoteAccountId))
                return VpsAccountBackend.ActiveBackend.ActiveRemoteAccountId.Trim();
            return _session != null && !string.IsNullOrWhiteSpace(_session.ActiveAccountId)
                ? _session.ActiveAccountId.Trim()
                : "DEFAULT_ACC";
        }

        private string ResolveSpaceApiBearerToken()
        {
            return VpsAccountBackend.ActiveBackend != null ? VpsAccountBackend.ActiveBackend.ActivePlayToken : null;
        }

        private bool IsSpaceApiOnline()
        {
            return Application.isPlaying && VpsAccountBackend.ActiveBackend != null && VpsAccountBackend.ActiveBackend.IsOnline;
        }

        private string CurrentCampaignId()
        {
            return _session != null ? (_session.CampaignId ?? "") : "";
        }

        private int ResolveHighestCampaignChapter()
        {
            var j = _session?.Journey;
            if (j == null) return 1;
            if (j.Chapter09Completed || j.CosmicAct09Completed) return 10;
            if (j.Chapter08Completed || j.CosmicAct08Completed) return 9;
            if (j.Chapter07Completed || j.CosmicAct07Completed) return 8;
            if (j.Chapter06Completed || j.CosmicAct06Completed) return 7;
            if (j.Chapter05Completed || j.CosmicAct05Completed) return 6;
            if (j.Chapter04Completed || j.CosmicAct04Completed) return 5;
            if (j.Chapter03Completed || j.CosmicAct03Completed) return 4;
            if (j.Chapter02Completed || j.CosmicAct02Completed) return 3;
            if (j.Chapter01Completed || j.CosmicAct01Completed) return 2;
            return 1;
        }

        private void SyncSpaceBountiesToSession()
        {
            if (_session == null || ActiveBountyBoard == null) return;
            if (_session.SpaceBounties == null)
                _session.SpaceBounties = new SpaceBountyBoardState();
            SpaceBountyAndEventSystem.SyncToSession(ActiveBountyBoard, _session.SpaceBounties);
        }

        public void EnsureSpaceBountiesInitialized(bool syncRemote = true)
        {
            string campaignId = CurrentCampaignId();
            if (!string.Equals(_bountySyncCampaignId, campaignId, StringComparison.Ordinal))
            {
                _bountySyncCampaignId = campaignId;
                _bountySyncEpoch++;
                _bountiesInitialized = false;
                ClearAllSpaceEventMarkers();
            }

            if (!_bountiesInitialized && _session?.SpaceBounties != null)
                ActiveBountyBoard = SpaceBountyAndEventSystem.LoadFromSession(_session.SpaceBounties);
            else if (ActiveBountyBoard == null)
                ActiveBountyBoard = new SpaceBountyBoardState();
            ActiveBountyBoard.EnsureInitialized();

            int pilotLvl = ResolveMainHeroLevel();
            int chapter = ResolveHighestCampaignChapter();
            int dayKey = SpaceBountyAndEventSystem.ComputeDayKeyUtc(DateTime.UtcNow);
            SpaceBountyAndEventSystem.RefreshBoardIfNeeded(ActiveBountyBoard, pilotLvl, chapter, dayKey);
            SyncSpaceBountiesToSession();
            ActiveSectorEvent = SpaceBountyAndEventSystem.GetActiveSectorEvent(chapter, dayKey);
            _bountiesInitialized = true;

            if (syncRemote && IsSpaceApiOnline())
            {
                try
                {
                    int reqEpoch = _bountySyncEpoch;
                    string reqCampaignId = campaignId;
                    var api = EnsureSpaceMissionsApiClient();
                    api.GetBounties(ResolveSpaceApiAccountId(), pilotLvl, chapter, ResolveSpaceApiBearerToken(), blocking: false, res =>
                    {
                        if (this == null || reqEpoch != _bountySyncEpoch || !string.Equals(reqCampaignId, CurrentCampaignId(), StringComparison.Ordinal))
                            return;
                        if (res == null || res.Status <= 0)
                            return;
                        if (res.Body == null || !res.Body.ok || res.Body.bounties == null)
                        {
                            Debug.LogWarning($"[SpaceBounties] GetBounties error (HTTP {res.Status}): {res.Body?.code} {res.Body?.error}");
                            return;
                        }
                        MergeRemoteBounties(res.Body.bounties);
                    });
                }
                catch (Exception ex)
                {
                    Debug.LogWarning($"[SpaceBounties] GetBounties exception (offline-safe): {ex.Message}");
                }
            }
            OnSpaceBountiesChanged?.Invoke();
        }

        private void MergeRemoteBounties(List<SpaceBountyDto> remoteList)
        {
            if (remoteList == null || remoteList.Count == 0 || ActiveBountyBoard == null) return;
            ActiveBountyBoard.EnsureInitialized();
            bool changed = false;

            for (int i = 0; i < remoteList.Count; i++)
            {
                var dto = remoteList[i];
                if (dto == null || string.IsNullOrWhiteSpace(dto.bountyId)) continue;
                string id = dto.bountyId.Trim();

                if (dto.completed)
                {
                    if (!ActiveBountyBoard.HasClaimed(id))
                    {
                        ActiveBountyBoard.CompletedBountyIds.Add(id);
                        changed = true;
                    }
                    if (RemoveBountyById(ActiveBountyBoard.ActiveBounties, id))
                    {
                        ClearMarkersForBounty(id);
                        changed = true;
                    }
                    var availCompleted = FindBountyInList(ActiveBountyBoard.AvailableBounties, id);
                    if (availCompleted != null && availCompleted.Status != SpaceBountyStatus.Completed)
                    {
                        availCompleted.Status = SpaceBountyStatus.Completed;
                        changed = true;
                    }
                    continue;
                }

                if (dto.expired)
                {
                    if (!ActiveBountyBoard.ExpiredBountyIds.Contains(id))
                    {
                        ActiveBountyBoard.ExpiredBountyIds.Add(id);
                        changed = true;
                    }
                    if (RemoveBountyById(ActiveBountyBoard.ActiveBounties, id))
                    {
                        ClearMarkersForBounty(id);
                        changed = true;
                    }
                    var availExpired = FindBountyInList(ActiveBountyBoard.AvailableBounties, id);
                    if (availExpired != null && availExpired.Status != SpaceBountyStatus.Expired)
                    {
                        availExpired.Status = SpaceBountyStatus.Expired;
                        changed = true;
                    }
                    continue;
                }

                // Importa ou sincroniza contratos no formato unificado bounty_* e eventual legado bty_*
                bool supportedId = id.StartsWith("bounty_", StringComparison.OrdinalIgnoreCase)
                    || id.StartsWith("bty_", StringComparison.OrdinalIgnoreCase);
                if (!supportedId) continue;

                if (dto.accepted)
                {
                    if (ActiveBountyBoard.ExpiredBountyIds.Contains(id))
                    {
                        if (RemoveBountyById(ActiveBountyBoard.ActiveBounties, id))
                        {
                            ClearMarkersForBounty(id);
                            changed = true;
                        }
                        continue;
                    }

                    var activeExisting = FindBountyInList(ActiveBountyBoard.ActiveBounties, id);
                    if (activeExisting != null)
                    {
                        if (ApplyRemoteFieldsToContract(activeExisting, dto, SpaceBountyStatus.Accepted))
                            changed = true;
                    }
                    else if (!ActiveBountyBoard.HasClaimed(id) && !ActiveBountyBoard.ExpiredBountyIds.Contains(id))
                    {
                        RemoveBountyById(ActiveBountyBoard.AvailableBounties, id);
                        ActiveBountyBoard.ActiveBounties.Add(BuildContractFromDto(dto, SpaceBountyStatus.Accepted));
                        changed = true;
                    }
                }
                else
                {
                    var availExisting = FindBountyInList(ActiveBountyBoard.AvailableBounties, id);
                    if (availExisting != null)
                    {
                        if (ApplyRemoteFieldsToContract(availExisting, dto, availExisting.Status))
                            changed = true;
                    }
                    else if (FindBountyInList(ActiveBountyBoard.ActiveBounties, id) == null
                        && !ActiveBountyBoard.HasClaimed(id)
                        && !ActiveBountyBoard.ExpiredBountyIds.Contains(id))
                    {
                        ActiveBountyBoard.AvailableBounties.Add(BuildContractFromDto(dto, SpaceBountyStatus.Available));
                        changed = true;
                    }
                }
            }

            if (changed)
            {
                SyncSpaceBountiesToSession();
                OnSpaceBountiesChanged?.Invoke();
            }
        }

        private SpaceBountyContract BuildContractFromDto(SpaceBountyDto dto, SpaceBountyStatus status)
        {
            string kindRaw = !string.IsNullOrWhiteSpace(dto.kind) ? dto.kind : dto.type;
            SpaceBountyAndEventSystem.TryParseKindKey(kindRaw, out var kind);
            string kindKey = SpaceBountyAndEventSystem.GetKindKey(kind);
            int parsedDay = SpaceBountyAndEventSystem.ParseDayKeyFromIso(dto.utcDay);
            int dayKey = parsedDay > 0 ? parsedDay : ActiveBountyBoard.SeedDayKey;
            string titlePt = !string.IsNullOrWhiteSpace(dto.titlePt) ? dto.titlePt : (dto.title ?? SpaceBountyAndEventSystem.GetKindLabel(kind, pt: true));
            string titleEn = !string.IsNullOrWhiteSpace(dto.titleEn) ? dto.titleEn : SpaceBountyAndEventSystem.GetKindLabel(kind, pt: false);
            string descPt = !string.IsNullOrWhiteSpace(dto.descriptionPt) ? dto.descriptionPt : (dto.description ?? "");
            string descEn = !string.IsNullOrWhiteSpace(dto.descriptionEn) ? dto.descriptionEn : "";
            string sectorNamePt = ResolveCanonicalSectorName(dto.planetId, dto.sectorName, wantPortuguese: true);
            string sectorNameEn = ResolveCanonicalSectorName(dto.planetId, dto.sectorName, wantPortuguese: false);

            return new SpaceBountyContract
            {
                BountyId = dto.bountyId.Trim(),
                Kind = kind,
                KindKey = kindKey,
                TitlePt = titlePt,
                TitleEn = titleEn,
                DescriptionPt = descPt,
                DescriptionEn = descEn,
                SectorPlanetId = dto.planetId ?? "",
                SectorNamePt = sectorNamePt,
                SectorNameEn = sectorNameEn,
                TargetCount = Math.Max(1, dto.targetCount),
                CurrentProgress = Math.Max(0, Math.Min(Math.Max(1, dto.targetCount), dto.progress)),
                RecommendedPilotLevel = Math.Max(1, dto.pilotLevel),
                ChapterOrder = Math.Max(1, dto.chapterOrder),
                SeedDayKey = dayKey,
                TimeLimitSeconds = dto.timeLimitSeconds > 0 ? dto.timeLimitSeconds : 420f,
                ElapsedSeconds = Math.Max(0f, dto.elapsedSeconds),
                RewardSovereigns = Math.Max(0, dto.rewardSovereigns),
                RewardPilotXp = Math.Max(0, dto.rewardPilotXp),
                RewardCrystalDust = Math.Max(0, dto.rewardCrystalDust),
                RewardBlueprintId = dto.blueprintId ?? "",
                Status = status
            };
        }

        private static bool ApplyRemoteFieldsToContract(SpaceBountyContract c, SpaceBountyDto dto, SpaceBountyStatus status)
        {
            if (c == null || dto == null) return false;
            bool changed = false;
            if (dto.rewardSovereigns > 0 && c.RewardSovereigns != dto.rewardSovereigns) { c.RewardSovereigns = dto.rewardSovereigns; changed = true; }
            if (dto.rewardPilotXp > 0 && c.RewardPilotXp != dto.rewardPilotXp) { c.RewardPilotXp = dto.rewardPilotXp; changed = true; }
            if (dto.rewardCrystalDust > 0 && c.RewardCrystalDust != dto.rewardCrystalDust) { c.RewardCrystalDust = dto.rewardCrystalDust; changed = true; }
            if (!string.IsNullOrEmpty(dto.blueprintId) && c.RewardBlueprintId != dto.blueprintId) { c.RewardBlueprintId = dto.blueprintId; changed = true; }
            if (!string.IsNullOrEmpty(dto.planetId) && string.IsNullOrEmpty(c.SectorPlanetId))
            {
                c.SectorPlanetId = dto.planetId;
                c.SectorNamePt = ResolveCanonicalSectorName(dto.planetId, dto.sectorName, wantPortuguese: true);
                c.SectorNameEn = ResolveCanonicalSectorName(dto.planetId, dto.sectorName, wantPortuguese: false);
                changed = true;
            }
            if (dto.targetCount > 0 && c.TargetCount != dto.targetCount) { c.TargetCount = dto.targetCount; changed = true; }
            if (dto.progress > c.CurrentProgress) { c.CurrentProgress = Math.Min(Math.Max(1, c.TargetCount), dto.progress); changed = true; }
            if (dto.timeLimitSeconds > 0 && Math.Abs(c.TimeLimitSeconds - dto.timeLimitSeconds) > 0.5f) { c.TimeLimitSeconds = dto.timeLimitSeconds; changed = true; }
            if (c.Status != status) { c.Status = status; changed = true; }
            return changed;
        }

        private static SpaceBountyContract FindBountyInList(List<SpaceBountyContract> list, string bountyId)
        {
            if (list == null || string.IsNullOrWhiteSpace(bountyId)) return null;
            for (int i = 0; i < list.Count; i++)
            {
                if (list[i] != null && string.Equals(list[i].BountyId, bountyId, StringComparison.OrdinalIgnoreCase))
                    return list[i];
            }
            return null;
        }

        private static bool RemoveBountyById(List<SpaceBountyContract> list, string bountyId)
        {
            if (list == null || string.IsNullOrWhiteSpace(bountyId)) return false;
            bool removed = false;
            for (int i = list.Count - 1; i >= 0; i--)
            {
                if (list[i] != null && string.Equals(list[i].BountyId, bountyId, StringComparison.OrdinalIgnoreCase))
                {
                    list.RemoveAt(i);
                    removed = true;
                }
            }
            return removed;
        }

        public void RefreshSpaceBounties(bool syncRemote = true)
        {
            _bountiesInitialized = false;
            EnsureSpaceBountiesInitialized(syncRemote);
        }

        public bool AcceptSpaceBounty(string bountyId, out string reason)
        {
            EnsureSpaceBountiesInitialized(syncRemote: false);
            bool ok = SpaceBountyAndEventSystem.AcceptBounty(ActiveBountyBoard, bountyId, out reason);
            if (!ok) return false;
            SyncSpaceBountiesToSession();

            GameLanguage lang = GameSettingsManager.CurrentLanguage;
            var contract = FindActiveBounty(bountyId);
            if (contract != null)
            {
                SpawnMarkersForBounty(contract);
                string title = FormatBountyTitleLocalized(contract, lang);
                OnToastMessage?.Invoke(PickSpaceEvent7(lang,
                    $"Contrato aceito: {title}",
                    $"Contrato aceite: {title}",
                    $"Contract accepted: {title}",
                    $"Contrat accepté : {title}",
                    $"Auftrag angenommen: {title}",
                    $"已接受悬赏：{title}",
                    $"تم قبول العقد: {title}"));
            }

            if (IsSpaceApiOnline())
            {
                try
                {
                    int reqEpoch = _bountySyncEpoch;
                    string reqCampaignId = CurrentCampaignId();
                    EnsureSpaceMissionsApiClient().AcceptBounty(
                        ResolveSpaceApiBearerToken(), ResolveSpaceApiAccountId(), bountyId, ResolveMainHeroLevel(), blocking: false, res =>
                        {
                            if (this == null || reqEpoch != _bountySyncEpoch || !string.Equals(reqCampaignId, CurrentCampaignId(), StringComparison.Ordinal))
                                return;
                            HandleSpaceBountyAcceptResponse(bountyId, res);
                        });
                }
                catch (Exception ex)
                {
                    Debug.LogWarning($"[SpaceBounties] AcceptBounty exception (offline-safe): {ex.Message}");
                }
            }

            OnSpaceBountiesChanged?.Invoke();
            return true;
        }

        private void HandleSpaceBountyAcceptResponse(string bountyId, VpsResult<SpaceBountyAcceptResponseDto> res)
        {
            if (res == null || res.Status <= 0) return;
            if (res.Body != null && res.Body.ok) return;

            string code = res.Body?.code ?? "";
            string err = res.Body?.error ?? "";
            Debug.LogWarning($"[SpaceBounties] AcceptBounty failed for '{bountyId}' (HTTP {res.Status}): {code} {err}");

            if (res.Status >= 400 && res.Status < 500 && ActiveBountyBoard != null)
            {
                bool terminal = string.Equals(code, "already_claimed", StringComparison.OrdinalIgnoreCase)
                    || string.Equals(code, "bounty_expired", StringComparison.OrdinalIgnoreCase)
                    || string.Equals(code, "expired", StringComparison.OrdinalIgnoreCase)
                    || res.Status == 410;
                if (terminal)
                {
                    RemoveBountyById(ActiveBountyBoard.ActiveBounties, bountyId);
                    ClearMarkersForBounty(bountyId);
                    if (string.Equals(code, "already_claimed", StringComparison.OrdinalIgnoreCase))
                    {
                        if (!ActiveBountyBoard.HasClaimed(bountyId))
                            ActiveBountyBoard.CompletedBountyIds.Add(bountyId);
                    }
                    else if (!ActiveBountyBoard.ExpiredBountyIds.Contains(bountyId))
                    {
                        ActiveBountyBoard.ExpiredBountyIds.Add(bountyId);
                    }
                    SyncSpaceBountiesToSession();
                    OnSpaceBountiesChanged?.Invoke();
                }

                GameLanguage lang = GameSettingsManager.CurrentLanguage;
                OnToastMessage?.Invoke(PickSpaceEvent7(lang,
                    "Servidor rejeitou o contrato espacial (sincronização atualizada).",
                    "O servidor rejeitou o contrato espacial (sincronização atualizada).",
                    "Server rejected the space contract (board synced).",
                    "Le serveur a refusé le contrat spatial (tableau synchronisé).",
                    "Server hat den Weltraumauftrag abgelehnt (Tafel synchronisiert).",
                    "服务器拒绝了该太空悬赏（已同步更新）。",
                    "رفض الخادم العقد الفضائي (تم تحديث اللوحة)."));
            }
        }

        private void HandleSpaceBountyCompleteResponse(string opLabel, string bountyId, VpsResult<SpaceBountyCompleteResponseDto> res)
        {
            if (res == null || res.Status <= 0) return;
            if (res.Body != null && res.Body.ok) return;
            Debug.LogWarning($"[SpaceBounties] {opLabel} failed for '{bountyId}' (HTTP {res.Status}): {res.Body?.code} {res.Body?.error}");
        }

        public bool TryNavigateToBounty(string bountyId)
        {
            var c = FindActiveBounty(bountyId);
            if (c == null) return false;

            string anchorBodyId = ResolveBountyAnchorBodyId(c.SectorPlanetId);
            if (!string.IsNullOrEmpty(anchorBodyId) && PhysicsWorld?.GetBody(anchorBodyId) != null)
            {
                SelectStarMapTarget(anchorBodyId);
                return EngageAutopilotToBody(anchorBodyId);
            }
            return false;
        }

        public void NotifySpaceBountyEnemyKilled(bool isHeavyOrConvoy = false)
        {
            if (ActiveBountyBoard?.ActiveBounties == null || ActiveBountyBoard.ActiveBounties.Count == 0)
                return;

            GameLanguage lang = GameSettingsManager.CurrentLanguage;
            bool anyChanged = false;
            for (int i = ActiveBountyBoard.ActiveBounties.Count - 1; i >= 0; i--)
            {
                var c = ActiveBountyBoard.ActiveBounties[i];
                if (c == null || c.Status != SpaceBountyStatus.Accepted) continue;
                bool match = c.Kind == SpaceBountyKind.CorsairHunt
                    || c.Kind == SpaceBountyKind.DistressBeacon
                    || (isHeavyOrConvoy && c.Kind == SpaceBountyKind.ConvoyIntercept);
                if (!match) continue;

                if (SpaceBountyAndEventSystem.ReportProgress(ActiveBountyBoard, c.BountyId, 1, out var updated))
                {
                    anyChanged = true;
                    if (updated.CurrentProgress >= Math.Max(1, updated.TargetCount))
                    {
                        ClaimOrCompleteBountyInternal(updated.BountyId, out _, emitEvent: false);
                    }
                    else
                    {
                        string title = FormatBountyTitleLocalized(updated, lang);
                        OnToastMessage?.Invoke($"{title}: {updated.CurrentProgress}/{updated.TargetCount}");
                    }
                }
            }
            if (anyChanged)
            {
                SyncSpaceBountiesToSession();
                OnSpaceBountiesChanged?.Invoke();
            }
        }

        public bool ClaimOrCompleteBounty(string bountyId, out SpaceBountyReward reward)
        {
            return ClaimOrCompleteBountyInternal(bountyId, out reward, emitEvent: true);
        }

        private bool DoesSectorEventMatchContract(SpaceSectorEventSpec evt, SpaceBountyContract contract)
        {
            if (evt == null || contract == null) return false;
            if (string.IsNullOrWhiteSpace(evt.SectorPlanetId) || string.IsNullOrWhiteSpace(contract.SectorPlanetId))
                return false;
            if (!string.Equals(evt.SectorPlanetId, contract.SectorPlanetId, StringComparison.OrdinalIgnoreCase))
                return false;
            if (contract.SeedDayKey > 0)
            {
                if (!string.IsNullOrEmpty(evt.EventId))
                {
                    string dayToken = $"_{contract.SeedDayKey}_";
                    if (evt.EventId.IndexOf(dayToken, StringComparison.Ordinal) < 0)
                        return false;
                }
                else if (ActiveBountyBoard != null && ActiveBountyBoard.SeedDayKey > 0
                    && ActiveBountyBoard.SeedDayKey != contract.SeedDayKey)
                {
                    return false;
                }
            }
            return true;
        }

        private bool ClaimOrCompleteBountyInternal(string bountyId, out SpaceBountyReward reward, bool emitEvent)
        {
            var contract = FindActiveBounty(bountyId);
            float elapsed = contract != null ? contract.ElapsedSeconds : 0f;
            bool eventMatches = DoesSectorEventMatchContract(ActiveSectorEvent, contract);
            GameLanguage lang = GameSettingsManager.CurrentLanguage;
            string sourceTitle = contract != null ? FormatBountyTitleLocalized(contract, lang) : FormatBountyKindLabel7(SpaceBountyKind.CorsairHunt, lang);

            reward = SpaceBountyAndEventSystem.CompleteBounty(ActiveBountyBoard, bountyId, requireTargetReached: true);
            if (!reward.Ok) return false;
            SyncSpaceBountiesToSession();

            float sovMult = eventMatches ? Mathf.Max(1f, ActiveSectorEvent.SovereignBonusMultiplier) : 1f;
            float xpMult = eventMatches ? Mathf.Max(1f, ActiveSectorEvent.PilotXpBonusMultiplier) : 1f;
            int totalSob = Mathf.RoundToInt(reward.SovereignsAwarded * sovMult);
            int totalXp = Mathf.RoundToInt(reward.PilotXpAwarded * xpMult);

            string blueprintToastSuffix = "";
            if (_session != null)
            {
                if (_session.Inventory != null)
                    _session.Inventory.Gold += totalSob;
                _session.CrystalDust += reward.CrystalDustAwarded;
                if (_session.PlayerSquad != null && totalXp > 0)
                {
                    for (int i = 0; i < _session.PlayerSquad.Count; i++)
                    {
                        var m = _session.PlayerSquad[i];
                        if (m != null && m.IsAlive)
                            ExperienceSystem.AwardExperience(m, totalXp, Math.Max(10, totalXp / 4), null);
                    }
                }
                if (!string.IsNullOrEmpty(reward.BlueprintIdAwarded))
                {
                    string bpId = reward.BlueprintIdAwarded.Trim();
                    string bpName = ResolveBlueprintDisplayName(bpId, lang);
                    var recipe = ShipForgeBlueprintSystem.GetRecipeByBlueprintId(bpId);
                    bool alreadyUnlocked = _session.Hangar != null && recipe != null
                        && ShipForgeBlueprintSystem.IsRecipeUnlocked(_session.Hangar, recipe);

                    // P0 fix: entrega o blueprint diretamente na mochila ANTES de tentar desbloquear na Forja!
                    var bpCandidates = new List<SpaceLootCandidate>(1)
                    {
                        new SpaceLootCandidate(bpId, 1, ItemQuality.Normal, isBp: true)
                    };
                    var bpGrant = GrantAndAnnounceSpaceLoot(SpaceLootSourceKind.BountyBonus, bpCandidates, sourceTitle);
                    bool bpOverflowed = bpGrant != null && bpGrant.TotalRoutedToOverflow > 0;
                    bool bpAddedToBag = bpGrant != null && bpGrant.TotalAddedToBackpack > 0;
                    bool unlockedNow = false;

                    if (bpAddedToBag && !bpOverflowed && !alreadyUnlocked)
                    {
                        var unlockRes = _session.UnlockShipForgeBlueprint(bpId);
                        unlockedNow = unlockRes.Ok;
                    }

                    string bpMsg = SpaceLootLocalizationCatalog.FormatBlueprintObtained(lang, bpName, unlockedNow, bpOverflowed);
                    if (bpAddedToBag && !bpOverflowed && alreadyUnlocked)
                    {
                        bpMsg += PickSpaceEvent7(lang,
                            " (duplicata mantida para reciclagem)",
                            " (duplicata mantida para reciclagem)",
                            " (duplicate kept for recycling)",
                            " (doublon conservé pour recyclage)",
                            " (Duplikat zum Recyceln behalten)",
                            "（重复蓝图已保留用于回收）",
                            " (تم الاحتفاظ بالنسخة المكررة لإعادة التدوير)");
                    }
                    blueprintToastSuffix = $" | {bpMsg}";
                }
                else
                {
                    _session.NotifyStateChanged();
                }
            }

            ClearMarkersForBounty(bountyId);

            if (IsSpaceApiOnline())
            {
                try
                {
                    int reqEpoch = _bountySyncEpoch;
                    string reqCampaignId = CurrentCampaignId();
                    EnsureSpaceMissionsApiClient().CompleteBounty(
                        ResolveSpaceApiBearerToken(), ResolveSpaceApiAccountId(), bountyId, true, elapsed, blocking: false, res =>
                        {
                            if (this == null || reqEpoch != _bountySyncEpoch || !string.Equals(reqCampaignId, CurrentCampaignId(), StringComparison.Ordinal))
                                return;
                            HandleSpaceBountyCompleteResponse("CompleteBounty", bountyId, res);
                        });
                }
                catch (Exception ex)
                {
                    Debug.LogWarning($"[SpaceBounties] CompleteBounty exception (offline-safe): {ex.Message}");
                }
            }

            string toast = PickSpaceEvent7(lang,
                $"Contrato concluído! +{totalSob:N0} SOB · +{totalXp:N0} XP · +{reward.CrystalDustAwarded} Pó de Cristal",
                $"Contrato concluído! +{totalSob:N0} SOB · +{totalXp:N0} XP · +{reward.CrystalDustAwarded} Pó de Cristal",
                $"Contract complete! +{totalSob:N0} SOB · +{totalXp:N0} XP · +{reward.CrystalDustAwarded} Crystal Dust",
                $"Contrat terminé ! +{totalSob:N0} SOB · +{totalXp:N0} XP · +{reward.CrystalDustAwarded} Poussière de cristal",
                $"Auftrag abgeschlossen! +{totalSob:N0} SOB · +{totalXp:N0} XP · +{reward.CrystalDustAwarded} Kristallstaub",
                $"悬赏完成！+{totalSob:N0} SOB · +{totalXp:N0} XP · +{reward.CrystalDustAwarded} 结晶粉尘",
                $"اكتمل العقد! +{totalSob:N0} SOB · +{totalXp:N0} XP · +{reward.CrystalDustAwarded} غبار بلوري");
            OnToastMessage?.Invoke(toast + blueprintToastSuffix);

            if (emitEvent)
                OnSpaceBountiesChanged?.Invoke();
            return true;
        }

        private void TickSpaceBountyEvents(float dt)
        {
            FlushPendingBountyGuardCleanup();

            if (!_bountiesInitialized)
                EnsureSpaceBountiesInitialized(syncRemote: false);

            _spaceEventAnimClock += dt;

            if (ActiveBountyBoard == null || ActiveBountyBoard.ActiveBounties == null || ActiveBountyBoard.ActiveBounties.Count == 0)
                return;

            _bountyExpiryTickAccum += dt;
            if (_bountyExpiryTickAccum >= 1.0f)
            {
                var prevActiveIds = new List<string>(ActiveBountyBoard.ActiveBounties.Count);
                var prevElapsed = new Dictionary<string, float>(ActiveBountyBoard.ActiveBounties.Count, StringComparer.OrdinalIgnoreCase);
                for (int i = 0; i < ActiveBountyBoard.ActiveBounties.Count; i++)
                {
                    var ab = ActiveBountyBoard.ActiveBounties[i];
                    if (ab != null && !string.IsNullOrWhiteSpace(ab.BountyId))
                    {
                        prevActiveIds.Add(ab.BountyId);
                        prevElapsed[ab.BountyId] = ab.ElapsedSeconds + _bountyExpiryTickAccum;
                    }
                }

                int expired = SpaceBountyAndEventSystem.FailExpiredBounties(ActiveBountyBoard, _bountyExpiryTickAccum);
                _bountyExpiryTickAccum = 0f;
                if (expired > 0)
                {
                    SyncSpaceBountiesToSession();
                    for (int i = 0; i < prevActiveIds.Count; i++)
                    {
                        string pid = prevActiveIds[i];
                        if (FindActiveBounty(pid) == null && ActiveBountyBoard.ExpiredBountyIds.Contains(pid))
                        {
                            ClearMarkersForBounty(pid);
                            if (IsSpaceApiOnline())
                            {
                                try
                                {
                                    float elapsedSec = prevElapsed.TryGetValue(pid, out float el) ? el : 0f;
                                    int reqEpoch = _bountySyncEpoch;
                                    string reqCampaignId = CurrentCampaignId();
                                    EnsureSpaceMissionsApiClient().CompleteBounty(
                                        ResolveSpaceApiBearerToken(), ResolveSpaceApiAccountId(), pid, false, elapsedSec, blocking: false, res =>
                                        {
                                            if (this == null || reqEpoch != _bountySyncEpoch || !string.Equals(reqCampaignId, CurrentCampaignId(), StringComparison.Ordinal))
                                                return;
                                            HandleSpaceBountyCompleteResponse("CompleteBounty(expired)", pid, res);
                                        });
                                }
                                catch (Exception ex)
                                {
                                    Debug.LogWarning($"[SpaceBounties] CompleteBounty(expired) exception: {ex.Message}");
                                }
                            }
                        }
                    }

                    GameLanguage lang = GameSettingsManager.CurrentLanguage;
                    OnToastMessage?.Invoke(PickSpaceEvent7(lang,
                        $"{expired} contrato(s) espacial(is) expirou/expiraram.",
                        $"{expired} contrato(s) espacial(is) expirou/expiraram.",
                        $"{expired} space contract(s) expired.",
                        $"{expired} contrat(s) spatial(aux) expiré(s).",
                        $"{expired} Weltraumauftrag/-aufträge abgelaufen.",
                        $"{expired} 个太空悬赏已过期。",
                        $"انتهت صلاحية {expired} عقد/عقود فضائية."));
                    OnSpaceBountiesChanged?.Invoke();
                }
            }

            if (_shipRoot == null || _spaceEventMarkers.Count == 0) return;
            Vector3 shipLocal = _shipRoot.transform.position - SpaceOriginOffset;
            GameLanguage activeLang = GameSettingsManager.CurrentLanguage;

            bool anyProgressEventNeeded = false;
            for (int i = _spaceEventMarkers.Count - 1; i >= 0; i--)
            {
                var m = _spaceEventMarkers[i];
                if (m == null || m.IsCompleted) continue;

                if (!string.IsNullOrEmpty(m.AnchorBodyId) && PhysicsWorld != null)
                {
                    var anchorBody = PhysicsWorld.GetBody(m.AnchorBodyId);
                    if (anchorBody != null)
                    {
                        m.LocalPos = ToV3(anchorBody.Position) + m.AnchorOffsetLocal;
                        if (m.VisualGo != null)
                            m.VisualGo.transform.localPosition = m.LocalPos;
                    }
                }

                AnimateSpaceEventMarker(m, dt);

                if (!m.IsObjectiveMarker) continue;
                float distSq = (shipLocal - m.LocalPos).sqrMagnitude;
                if (distSq <= m.InteractionRadius * m.InteractionRadius)
                {
                    m.IsCompleted = true;
                    Vector3 worldPos = SpaceOriginOffset + m.LocalPos;
                    SpawnUniqueRingWaveVfx(worldPos, new Color(0.28f, 0.96f, 0.80f), 6f, 44f, 0.9f);
                    if (m.VisualGo != null) m.VisualGo.SetActive(false);

                    if (SpaceBountyAndEventSystem.ReportProgress(ActiveBountyBoard, m.BountyId, 1, out var updated))
                    {
                        anyProgressEventNeeded = true;
                        if (updated.CurrentProgress >= Math.Max(1, updated.TargetCount))
                        {
                            ClaimOrCompleteBountyInternal(updated.BountyId, out _, emitEvent: false);
                        }
                        else
                        {
                            string lbl = m.GetLocalizedLabel(activeLang);
                            OnToastMessage?.Invoke(PickSpaceEvent7(activeLang,
                                $"{lbl} concluído! ({updated.CurrentProgress}/{updated.TargetCount})",
                                $"{lbl} concluído! ({updated.CurrentProgress}/{updated.TargetCount})",
                                $"{lbl} complete! ({updated.CurrentProgress}/{updated.TargetCount})",
                                $"{lbl} terminé ! ({updated.CurrentProgress}/{updated.TargetCount})",
                                $"{lbl} abgeschlossen! ({updated.CurrentProgress}/{updated.TargetCount})",
                                $"{lbl} 完成！({updated.CurrentProgress}/{updated.TargetCount})",
                                $"اكتمل {lbl}! ({updated.CurrentProgress}/{updated.TargetCount})"));
                        }
                    }
                }
            }

            if (anyProgressEventNeeded)
            {
                SyncSpaceBountiesToSession();
                OnSpaceBountiesChanged?.Invoke();
            }
        }

        private void AnimateSpaceEventMarker(SpaceEventWorldMarker m, float dt)
        {
            if (m.VisualGo != null)
                m.VisualGo.transform.Rotate(Vector3.up, dt * 16f, Space.Self);

            if (m.HaloTransform != null)
                m.HaloTransform.Rotate(new Vector3(12f, 34f, 18f) * dt, Space.Self);

            float t = _spaceEventAnimClock + m.PhaseOffset;
            float strobeCycle = Mathf.Repeat(t * 1.45f, 1f);
            float strobePulse = strobeCycle < 0.14f ? 1.0f : (strobeCycle > 0.22f && strobeCycle < 0.34f ? 0.85f : 0.12f);

            if (m.NavLight != null)
                m.NavLight.intensity = m.BaseLightIntensity * (0.25f + strobePulse * 0.95f);

            for (int s = 0; s < m.StrobeMats.Count; s++)
            {
                var sm = m.StrobeMats[s];
                if (sm == null) continue;
                Color c = m.AccentColor * (0.35f + strobePulse * 1.85f);
                c.a = 1f;
                if (sm.HasProperty("_EmissionColor")) sm.SetColor("_EmissionColor", c);
                if (sm.HasProperty("_BaseColor")) sm.SetColor("_BaseColor", c);
                if (sm.HasProperty("_Color")) sm.SetColor("_Color", c);
            }

            if (m.PingRingTransform != null)
            {
                float pingT = Mathf.Repeat(t / 2.8f, 1f);
                float ease = 1f - Mathf.Pow(1f - pingT, 2f);
                float scale = m.BasePingScale * (0.85f + ease * 2.15f);
                m.PingRingTransform.localScale = new Vector3(scale, scale, 1f);
                if (m.PingRingMat != null)
                {
                    Color pc = m.AccentColor;
                    pc.a = (1f - pingT) * 0.42f;
                    if (m.PingRingMat.HasProperty("_TintColor")) m.PingRingMat.SetColor("_TintColor", pc);
                    if (m.PingRingMat.HasProperty("_BaseColor")) m.PingRingMat.SetColor("_BaseColor", pc);
                    if (m.PingRingMat.HasProperty("_Color")) m.PingRingMat.SetColor("_Color", pc);
                }
            }
        }

        private void SpawnMarkersForBounty(SpaceBountyContract contract)
        {
            if (contract == null || _worldRoot == null) return;
            Vector3 anchor = ResolveBountyAnchorLocal(contract.SectorPlanetId);

            if (contract.Kind == SpaceBountyKind.CorsairHunt)
            {
                SpawnBountyHostileShips(contract, anchor, isDistressRaider: false);
                return;
            }
            if (contract.Kind == SpaceBountyKind.DistressBeacon)
            {
                Vector3 beaconPos = anchor + new Vector3(145f, 22f, 165f);
                CreateSpaceEventMarker(
                    contract,
                    beaconPos,
                    "Sinal de Socorro",
                    "Distress Beacon",
                    new Color(0.24f, 0.98f, 0.72f, 0.95f),
                    radius: 95f,
                    isObjectiveMarker: false);
                SpawnBountyHostileShips(contract, beaconPos, isDistressRaider: true);
                return;
            }
            if (contract.Kind == SpaceBountyKind.ConvoyIntercept)
            {
                for (int i = 0; i < Math.Max(1, contract.TargetCount); i++)
                {
                    Vector3 p = anchor + new Vector3((i - 1) * 95f, ((i % 2) * 14f - 7f), 190f + i * 35f);
                    CreateSpaceEventMarker(
                        contract,
                        p,
                        "Comboio Arconte",
                        "Archon Convoy",
                        new Color(1.00f, 0.44f, 0.20f, 0.95f),
                        radius: 75f,
                        isObjectiveMarker: true);
                }
                return;
            }

            if (contract.Kind == SpaceBountyKind.AnomalyScan)
            {
                int count = Math.Max(1, contract.TargetCount);
                for (int i = 0; i < count; i++)
                {
                    float ang = i * (Mathf.PI * 2f / count) + 0.4f;
                    Vector3 p = anchor + new Vector3(Mathf.Cos(ang) * 190f, ((i % 2) * 20f - 10f), Mathf.Sin(ang) * 190f + 120f);
                    CreateSpaceEventMarker(
                        contract,
                        p,
                        $"Anomalia {i + 1}",
                        $"Anomaly {i + 1}",
                        new Color(0.68f, 0.36f, 1.00f, 0.95f),
                        radius: 90f,
                        isObjectiveMarker: true);
                }
            }
        }

        private void SpawnBountyHostileShips(SpaceBountyContract contract, Vector3 centerLocal, bool isDistressRaider)
        {
            if (contract == null || _worldRoot == null) return;
            if (_enemyGuardsContainer == null)
            {
                var container = new GameObject("EnemyGuardsContainer");
                container.transform.SetParent(_worldRoot, false);
                _enemyGuardsContainer = container.transform;
            }

            string anchorBodyId = ResolveBountyAnchorBodyId(contract.SectorPlanetId);
            if (string.IsNullOrWhiteSpace(anchorBodyId))
                anchorBodyId = "planet_terra_verde";
            string planetDisplay = ResolveCanonicalSectorName(contract.SectorPlanetId, anchorBodyId, wantPortuguese: true);

            int count = Math.Max(1, contract.TargetCount);
            if (!_bountySpawnedGuards.TryGetValue(contract.BountyId, out var spawnedList))
            {
                spawnedList = new List<EnemyGuardShip>(count);
                _bountySpawnedGuards[contract.BountyId] = spawnedList;
            }

            for (int i = 0; i < count; i++)
            {
                float ang = (i / (float)count) * Mathf.PI * 2f + (isDistressRaider ? 0.35f : 0f);
                float ringR = isDistressRaider ? 85f + (i % 2) * 32f : 115f + (i % 2) * 44f;
                float elev = ((i % 3) - 1) * 18f;
                Vector3 offset = new Vector3(Mathf.Cos(ang) * ringR, elev, Mathf.Sin(ang) * ringR);
                Vector3 worldPos = SpaceOriginOffset + centerLocal + offset;
                int variant = i % 3;

                int prevCount = _enemyGuards.Count;
                SpawnEnemyGuardInstance(
                    anchorBodyId,
                    planetDisplay,
                    variant: variant,
                    isBoss: false,
                    isSectorRoamer: true,
                    initialWorldPos: worldPos,
                    orbitRadius: ringR,
                    orbitAngle: ang,
                    orbitSpeed: isDistressRaider ? 0.16f : 0.12f,
                    elevation: elev,
                    roamAnchorOffset: centerLocal,
                    slotIndex: 900 + i);

                if (_enemyGuards.Count > prevCount)
                {
                    var guard = _enemyGuards[_enemyGuards.Count - 1];
                    if (guard != null)
                    {
                        guard.DisplayNamePt = isDistressRaider ? "Invasor de Socorro" : "Corsário Procurado";
                        guard.DisplayNameEn = isDistressRaider ? "Distress Raider" : "Wanted Corsair";
                        guard.RoleTagPt = isDistressRaider ? "SAQUEADOR" : "CORSÁRIO";
                        guard.RoleTagEn = isDistressRaider ? "RAIDER" : "CORSAIR";
                        spawnedList.Add(guard);
                    }
                }
            }
        }

        private void CreateSpaceEventMarker(
            SpaceBountyContract contract,
            Vector3 localPos,
            string ptLabel,
            string enLabel,
            Color color,
            float radius,
            bool isObjectiveMarker = true)
        {
            if (_spaceEventsRoot == null)
            {
                var root = new GameObject("SpaceBountyEventsRoot");
                _spaceEventsRoot = root.transform;
                _spaceEventsRoot.SetParent(_worldRoot, false);
                _spaceEventsRoot.localPosition = Vector3.zero;
            }

            var ownedMats = new List<Material>(8);
            var strobeMats = new List<Material>(2);

            var rootGo = new GameObject($"SpaceEvent_{contract.KindKey}_{_spaceEventMarkers.Count}");
            rootGo.transform.SetParent(_spaceEventsRoot, false);
            rootGo.transform.localPosition = localPos;
            rootGo.transform.localRotation = Quaternion.identity;

            // Real PBR beacon/relay FBX from Models/SpaceProps/ (zero boxy cubes)
            string primaryPath;
            string fallbackPath = SpaceBountyBeaconDefaultPath;
            switch (contract.Kind)
            {
                case SpaceBountyKind.DistressBeacon:
                    primaryPath = SpaceBountyDistressBeaconPath;
                    break;
                case SpaceBountyKind.ConvoyIntercept:
                    primaryPath = SpaceBountyConvoyPylonPath;
                    break;
                case SpaceBountyKind.AnomalyScan:
                    primaryPath = SpaceBountyAnomalyEmitterPath;
                    fallbackPath = SpaceBountyAnomalyFallbackPath;
                    break;
                default:
                    primaryPath = SpaceBountyBeaconDefaultPath;
                    break;
            }

            var bodyGo = InstantiateSpacePropOrSmoothFallback(
                primaryPath,
                "BeaconPbrBody",
                rootGo.transform,
                fitTargetRadius: 6.2f,
                secondaryResourcePath: fallbackPath,
                fallbackLonSegs: 20,
                fallbackLatSegs: 14);
            StripPhysicsComponents(bodyGo);

            Shader litShader = (_litTemplate != null ? _litTemplate.shader : null)
                ?? Shader.Find("Universal Render Pipeline/Lit")
                ?? Shader.Find("Standard");
            Material primaryAccentMat = null;
            if (litShader != null)
            {
                var renderers = bodyGo.GetComponentsInChildren<Renderer>(true);
                for (int r = 0; r < renderers.Length; r++)
                {
                    var ren = renderers[r];
                    if (ren == null) continue;
                    var srcMats = ren.sharedMaterials;
                    int mLen = Mathf.Max(1, srcMats != null ? srcMats.Length : 1);
                    var clonedMats = new Material[mLen];
                    for (int m = 0; m < mLen; m++)
                    {
                        Material src = (srcMats != null && m < srcMats.Length) ? srcMats[m] : null;
                        var mat = src != null ? new Material(src) : new Material(litShader);
                        mat.name = $"Mat_SpaceEventBody_{contract.KindKey}_{r}_{m}";
                        if (src == null)
                        {
                            Color metalCol = Color.Lerp(new Color(0.28f, 0.32f, 0.38f, 1f), color, 0.28f);
                            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", metalCol);
                            if (mat.HasProperty("_Color")) mat.SetColor("_Color", metalCol);
                            if (mat.HasProperty("_Metallic")) mat.SetFloat("_Metallic", 0.72f);
                            if (mat.HasProperty("_Smoothness")) mat.SetFloat("_Smoothness", 0.58f);
                        }
                        if (mat.HasProperty("_EmissionColor"))
                        {
                            mat.EnableKeyword("_EMISSION");
                            mat.SetColor("_EmissionColor", color * 0.65f);
                        }
                        ownedMats.Add(mat);
                        if (primaryAccentMat == null) primaryAccentMat = mat;
                        clonedMats[m] = mat;
                    }
                    ren.sharedMaterials = clonedMats;
                    ren.shadowCastingMode = ShadowCastingMode.Off;
                    ren.receiveShadows = false;
                }
            }

            // Rotating Fresnel Halo Ring
            var haloGo = InstantiateSpacePropOrSmoothFallback(
                SpaceBountyHaloRingPath,
                "BeaconFresnelHalo",
                rootGo.transform,
                fitTargetRadius: 9.2f,
                secondaryResourcePath: null,
                fallbackLonSegs: 24,
                fallbackLatSegs: 12);
            StripPhysicsComponents(haloGo);
            haloGo.transform.localRotation = Quaternion.Euler(70f, 15f, 0f);
            Material haloMat = CreateBeaconFresnelOrGlowMaterial($"Mat_SpaceEventHalo_{contract.KindKey}", color, fresnelPower: 2.3f, intensity: 1.45f);
            if (haloMat != null)
            {
                ownedMats.Add(haloMat);
                if (primaryAccentMat == null) primaryAccentMat = haloMat;
                foreach (var hr in haloGo.GetComponentsInChildren<Renderer>(true))
                {
                    if (hr == null) continue;
                    hr.sharedMaterial = haloMat;
                    hr.shadowCastingMode = ShadowCastingMode.Off;
                    hr.receiveShadows = false;
                }
            }

            // Blinking navigation strobe lights (top & bottom emitters + soft point light)
            Shader strobeShader = Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("Unlit/Color") ?? Shader.Find("Sprites/Default");
            float[] strobeOffsetsY = { 6.8f, -6.4f };
            for (int s = 0; s < strobeOffsetsY.Length; s++)
            {
                Material sMat = strobeShader != null ? new Material(strobeShader) { name = $"Mat_SpaceEventStrobe_{s}" } : null;
                if (sMat != null)
                {
                    if (sMat.HasProperty("_BaseColor")) sMat.SetColor("_BaseColor", color * 1.6f);
                    if (sMat.HasProperty("_Color")) sMat.SetColor("_Color", color * 1.6f);
                    ownedMats.Add(sMat);
                    strobeMats.Add(sMat);
                }
                var strobeGo = CreateMeshVisualObject(
                    $"BeaconNavStrobe_{s}",
                    rootGo.transform,
                    GetOrCreateCachedSmoothSphereMesh(12, 8),
                    sMat,
                    castShadows: false,
                    receiveShadows: false);
                strobeGo.transform.localPosition = new Vector3(0f, strobeOffsetsY[s], 0f);
                strobeGo.transform.localScale = Vector3.one * 1.35f;
            }

            var lightGo = new GameObject("BeaconNavLight");
            lightGo.transform.SetParent(rootGo.transform, false);
            lightGo.transform.localPosition = new Vector3(0f, 7.2f, 0f);
            var navLight = lightGo.AddComponent<Light>();
            navLight.type = LightType.Point;
            navLight.color = color;
            navLight.intensity = 18f;
            navLight.range = 46f;
            navLight.shadows = LightShadows.None;

            // Subtle expanding ping ring
            Material pingMat = CreateBeaconPingRingMaterial($"Mat_SpaceEventPing_{contract.KindKey}", color);
            if (pingMat != null) ownedMats.Add(pingMat);
            var pingGo = CreateMeshVisualObject(
                "BeaconPingRing",
                rootGo.transform,
                GetOrCreateUnitQuadMesh(),
                pingMat,
                castShadows: false,
                receiveShadows: false);
            pingGo.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            pingGo.transform.localScale = new Vector3(9f, 9f, 1f);

            string anchorBodyId = ResolveBountyAnchorBodyId(contract.SectorPlanetId);
            string resolvedAnchorId = "";
            Vector3 anchorOffsetLocal = Vector3.zero;
            if (PhysicsWorld != null && !string.IsNullOrEmpty(anchorBodyId))
            {
                var anchorBody = PhysicsWorld.GetBody(anchorBodyId);
                if (anchorBody != null)
                {
                    resolvedAnchorId = anchorBody.BodyId ?? anchorBodyId;
                    anchorOffsetLocal = localPos - ToV3(anchorBody.Position);
                }
            }

            var marker = new SpaceEventWorldMarker
            {
                BountyId = contract.BountyId,
                Kind = contract.Kind,
                LabelPt = ptLabel,
                LabelEn = enLabel,
                LocalPos = localPos,
                AnchorBodyId = resolvedAnchorId,
                AnchorOffsetLocal = anchorOffsetLocal,
                InteractionRadius = radius,
                IsObjectiveMarker = isObjectiveMarker,
                IsCompleted = false,
                VisualGo = rootGo,
                OwnedMat = primaryAccentMat,
                HaloTransform = haloGo.transform,
                PingRingTransform = pingGo.transform,
                PingRingMat = pingMat,
                NavLight = navLight,
                AccentColor = color,
                PhaseOffset = _spaceEventMarkers.Count * 0.73f,
                BasePingScale = 9.5f,
                BaseLightIntensity = 18f
            };
            marker.StrobeMats.AddRange(strobeMats);
            marker.OwnedMaterials.AddRange(ownedMats);
            _spaceEventMarkers.Add(marker);
        }

        private Material CreateBeaconFresnelOrGlowMaterial(string name, Color color, float fresnelPower, float intensity)
        {
            if (_atmosphereShader != null)
            {
                var mat = new Material(_atmosphereShader) { name = name };
                if (mat.HasProperty("_AtmosphereColor")) mat.SetColor("_AtmosphereColor", color);
                if (mat.HasProperty("_FresnelPower")) mat.SetFloat("_FresnelPower", fresnelPower);
                if (mat.HasProperty("_Intensity")) mat.SetFloat("_Intensity", intensity);
                if (mat.HasProperty("_SunWorldPos"))
                    mat.SetVector("_SunWorldPos", new Vector4(SpaceOriginOffset.x, SpaceOriginOffset.y, SpaceOriginOffset.z, 1f));
                mat.renderQueue = (int)RenderQueue.Transparent + 12;
                return mat;
            }
            var fallbackShader = Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("Sprites/Default");
            if (fallbackShader == null) return null;
            var glow = new Material(fallbackShader) { name = name };
            Color c = color;
            c.a = 0.52f;
            if (glow.HasProperty("_BaseColor")) glow.SetColor("_BaseColor", c);
            if (glow.HasProperty("_Color")) glow.SetColor("_Color", c);
            if (glow.HasProperty("_Surface")) glow.SetFloat("_Surface", 1f);
            if (glow.HasProperty("_SrcBlend")) glow.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
            if (glow.HasProperty("_DstBlend")) glow.SetFloat("_DstBlend", (float)BlendMode.One);
            if (glow.HasProperty("_ZWrite")) glow.SetFloat("_ZWrite", 0f);
            glow.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            glow.SetOverrideTag("RenderType", "Transparent");
            glow.renderQueue = (int)RenderQueue.Transparent + 12;
            return glow;
        }

        private Material CreateBeaconPingRingMaterial(string name, Color color)
        {
            var ringMat = SecretPlanetMaterialFactory.CreateOrbitalRingMaterial(1.05f);
            if (ringMat != null)
            {
                ringMat.name = name;
                Color c = color;
                c.a = 0.38f;
                if (ringMat.HasProperty("_TintColor")) ringMat.SetColor("_TintColor", c);
                if (ringMat.HasProperty("_BaseColor")) ringMat.SetColor("_BaseColor", c);
                if (ringMat.HasProperty("_Color")) ringMat.SetColor("_Color", c);
                return ringMat;
            }
            return CreateBeaconFresnelOrGlowMaterial(name, color, fresnelPower: 1.5f, intensity: 0.9f);
        }

        private void ClearBountySpawnedGuards(string bountyId)
        {
            if (string.IsNullOrWhiteSpace(bountyId)) return;
            if (!_bountySpawnedGuards.TryGetValue(bountyId, out var guards)) return;
            _bountySpawnedGuards.Remove(bountyId);
            if (guards == null) return;

            for (int i = 0; i < guards.Count; i++)
            {
                var g = guards[i];
                if (g == null) continue;
                g.RespawnTimer = 0f;
                if (g.IsAlive)
                {
                    g.IsAlive = false;
                    if (g.Root != null) g.Root.gameObject.SetActive(false);
                }
                if (_lockedEnemy == g) _lockedEnemy = null;
                if (!_pendingBountyGuardCleanup.Contains(g))
                    _pendingBountyGuardCleanup.Add(g);
            }
        }

        private void FlushPendingBountyGuardCleanup()
        {
            if (_pendingBountyGuardCleanup.Count == 0) return;
            for (int i = 0; i < _pendingBountyGuardCleanup.Count; i++)
            {
                var g = _pendingBountyGuardCleanup[i];
                if (g == null) continue;
                if (_lockedEnemy == g) _lockedEnemy = null;
                _enemyGuards.Remove(g);
                if (g.Root != null)
                    SafeDestroy(g.Root.gameObject);
            }
            _pendingBountyGuardCleanup.Clear();
        }

        private void ClearMarkersForBounty(string bountyId)
        {
            ClearBountySpawnedGuards(bountyId);

            for (int i = _spaceEventMarkers.Count - 1; i >= 0; i--)
            {
                var m = _spaceEventMarkers[i];
                if (m == null || !string.Equals(m.BountyId, bountyId, StringComparison.OrdinalIgnoreCase)) continue;
                if (m.VisualGo != null) SafeDestroy(m.VisualGo);
                for (int k = 0; k < m.OwnedMaterials.Count; k++)
                {
                    if (m.OwnedMaterials[k] != null) SafeDestroy(m.OwnedMaterials[k]);
                }
                if (m.OwnedMat != null && !m.OwnedMaterials.Contains(m.OwnedMat))
                    SafeDestroy(m.OwnedMat);
                _spaceEventMarkers.RemoveAt(i);
            }
        }

        private void ClearAllSpaceEventMarkers()
        {
            foreach (var kv in _bountySpawnedGuards)
            {
                var guards = kv.Value;
                if (guards == null) continue;
                for (int i = 0; i < guards.Count; i++)
                {
                    var g = guards[i];
                    if (g == null) continue;
                    g.RespawnTimer = 0f;
                    if (_lockedEnemy == g) _lockedEnemy = null;
                    if (!_pendingBountyGuardCleanup.Contains(g))
                        _pendingBountyGuardCleanup.Add(g);
                }
            }
            _bountySpawnedGuards.Clear();
            FlushPendingBountyGuardCleanup();

            for (int i = _spaceEventMarkers.Count - 1; i >= 0; i--)
            {
                var m = _spaceEventMarkers[i];
                if (m == null) continue;
                if (m.VisualGo != null) SafeDestroy(m.VisualGo);
                for (int k = 0; k < m.OwnedMaterials.Count; k++)
                {
                    if (m.OwnedMaterials[k] != null) SafeDestroy(m.OwnedMaterials[k]);
                }
                if (m.OwnedMat != null && !m.OwnedMaterials.Contains(m.OwnedMat))
                    SafeDestroy(m.OwnedMat);
            }
            _spaceEventMarkers.Clear();
            if (_spaceEventsRoot != null)
            {
                SafeDestroy(_spaceEventsRoot.gameObject);
                _spaceEventsRoot = null;
            }
        }

        private string ResolveBountyAnchorBodyId(string sectorPlanetId)
        {
            if (string.IsNullOrWhiteSpace(sectorPlanetId))
                return "";
            if (StarMapAtlasRules.TryGetCampaignWaypoint(sectorPlanetId, out var wp)
                && !string.IsNullOrWhiteSpace(wp.AnchorBodyId))
                return wp.AnchorBodyId;
            return sectorPlanetId;
        }

        private Vector3 ResolveBountyAnchorLocal(string sectorPlanetId)
        {
            string anchorBodyId = ResolveBountyAnchorBodyId(sectorPlanetId);
            if (PhysicsWorld != null && !string.IsNullOrEmpty(anchorBodyId))
            {
                var body = PhysicsWorld.GetBody(anchorBodyId);
                if (body != null)
                {
                    float offsetDist = Mathf.Max(260f, body.SurfaceRadius + 160f);
                    return ToV3(body.Position) + new Vector3(offsetDist, 18f, 0f);
                }
            }
            return PhysicsWorld?.Ship != null ? ToV3(PhysicsWorld.Ship.Position) + new Vector3(0f, 10f, 220f) : Vector3.zero;
        }

        private SpaceBountyContract FindActiveBounty(string bountyId)
        {
            if (ActiveBountyBoard?.ActiveBounties == null || string.IsNullOrWhiteSpace(bountyId)) return null;
            for (int i = 0; i < ActiveBountyBoard.ActiveBounties.Count; i++)
            {
                var c = ActiveBountyBoard.ActiveBounties[i];
                if (c != null && string.Equals(c.BountyId, bountyId, StringComparison.OrdinalIgnoreCase))
                    return c;
            }
            return null;
        }
    }
}
