using System;
using System.Collections.Generic;
using PlanetDiscover.Backend;
using PlanetDiscover.Core;
using PlanetDiscover.Core.Combat;
using PlanetDiscover.Core.Cosmos;
using UnityEngine;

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
        public bool IsCompleted;
        public GameObject VisualGo;
        public Material OwnedMat;
    }

    /// <summary>
    /// Execução 3D e sincronização offline-safe dos 4 tipos de Contratos/Eventos Espaciais
    /// (`CorsairHunt`, `DistressBeacon`, `ConvoyIntercept`, `AnomalyScan`) em espaço aberto.
    /// Reutiliza modelos/primitivas/VFX existentes (0 Rigidbody, 0 MeshCollider, 0 assets 3D novos).
    /// </summary>
    public sealed partial class SpaceFlightWorld3DController
    {
        public SpaceBountyBoardState ActiveBountyBoard { get; private set; } = new SpaceBountyBoardState();
        public SpaceSectorEventSpec ActiveSectorEvent { get; private set; }
        public IReadOnlyList<SpaceEventWorldMarker> ActiveSpaceEventMarkers => _spaceEventMarkers;

        public event Action OnSpaceBountiesChanged;

        private readonly List<SpaceEventWorldMarker> _spaceEventMarkers = new List<SpaceEventWorldMarker>(8);
        private Transform _spaceEventsRoot;
        private SpaceMissionsApiClient _spaceMissionsApi;
        private bool _bountiesInitialized;
        private float _bountyExpiryTickAccum;

        private SpaceMissionsApiClient EnsureSpaceMissionsApiClient()
        {
            if (_spaceMissionsApi == null)
            {
                string baseUrl = VpsAccountBackend.ActiveBackend != null
                    ? VpsAccountBackend.ActiveBackend.ActiveApiBaseUrl
                    : BackendEndpointConfig.ResolveApiBaseUrl();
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
                    var api = EnsureSpaceMissionsApiClient();
                    api.GetBounties(ResolveSpaceApiAccountId(), pilotLvl, chapter, ResolveSpaceApiBearerToken(), blocking: false, res =>
                    {
                        if (res == null || res.Status <= 0 || res.Body == null || !res.Body.ok || res.Body.bounties == null)
                            return;
                        MergeRemoteBounties(res.Body.bounties);
                    });
                }
                catch { /* Offline-safe */ }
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
                    var activeExisting = FindBountyInList(ActiveBountyBoard.ActiveBounties, id);
                    if (activeExisting != null)
                    {
                        if (ApplyRemoteFieldsToContract(activeExisting, dto, SpaceBountyStatus.Accepted))
                            changed = true;
                    }
                    else if (!ActiveBountyBoard.HasClaimed(id))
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
            string titleEn = !string.IsNullOrWhiteSpace(dto.titleEn) ? dto.titleEn : (dto.title ?? SpaceBountyAndEventSystem.GetKindLabel(kind, pt: false));
            string descPt = !string.IsNullOrWhiteSpace(dto.descriptionPt) ? dto.descriptionPt : (dto.description ?? "");
            string descEn = !string.IsNullOrWhiteSpace(dto.descriptionEn) ? dto.descriptionEn : (dto.description ?? "");
            string sectorName = dto.sectorName ?? "";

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
                SectorNamePt = sectorName,
                SectorNameEn = sectorName,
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
            if (!string.IsNullOrEmpty(dto.planetId) && string.IsNullOrEmpty(c.SectorPlanetId)) { c.SectorPlanetId = dto.planetId; changed = true; }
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

            var contract = FindActiveBounty(bountyId);
            if (contract != null)
            {
                SpawnMarkersForBounty(contract);
                OnToastMessage?.Invoke(TLocal(
                    $"Contrato aceito: {contract.TitlePt}",
                    $"Contract accepted: {contract.TitleEn}"));
            }

            if (IsSpaceApiOnline())
            {
                try
                {
                    EnsureSpaceMissionsApiClient().AcceptBounty(
                        ResolveSpaceApiBearerToken(), ResolveSpaceApiAccountId(), bountyId, ResolveMainHeroLevel(), blocking: false, _ => { });
                }
                catch { /* Offline-safe */ }
            }

            OnSpaceBountiesChanged?.Invoke();
            return true;
        }

        public bool TryNavigateToBounty(string bountyId)
        {
            var c = FindActiveBounty(bountyId);
            if (c == null) return false;

            if (!string.IsNullOrEmpty(c.SectorPlanetId) && PhysicsWorld?.GetBody(c.SectorPlanetId) != null)
            {
                SelectStarMapTarget(c.SectorPlanetId);
                return EngageAutopilotToBody(c.SectorPlanetId);
            }
            return false;
        }

        public void NotifySpaceBountyEnemyKilled(bool isHeavyOrConvoy = false)
        {
            if (ActiveBountyBoard?.ActiveBounties == null || ActiveBountyBoard.ActiveBounties.Count == 0)
                return;

            bool anyChanged = false;
            for (int i = ActiveBountyBoard.ActiveBounties.Count - 1; i >= 0; i--)
            {
                var c = ActiveBountyBoard.ActiveBounties[i];
                if (c == null || c.Status != SpaceBountyStatus.Accepted) continue;
                bool match = c.Kind == SpaceBountyKind.CorsairHunt
                    || (isHeavyOrConvoy && c.Kind == SpaceBountyKind.ConvoyIntercept);
                if (!match) continue;

                if (SpaceBountyAndEventSystem.ReportProgress(ActiveBountyBoard, c.BountyId, 1, out var updated))
                {
                    anyChanged = true;
                    if (updated.CurrentProgress >= Math.Max(1, updated.TargetCount))
                    {
                        ClaimOrCompleteBounty(updated.BountyId, out _);
                    }
                    else
                    {
                        OnToastMessage?.Invoke(TLocal(
                            $"{updated.TitlePt}: {updated.CurrentProgress}/{updated.TargetCount}",
                            $"{updated.TitleEn}: {updated.CurrentProgress}/{updated.TargetCount}"));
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
            var contract = FindActiveBounty(bountyId);
            float elapsed = contract != null ? contract.ElapsedSeconds : 0f;
            reward = SpaceBountyAndEventSystem.CompleteBounty(ActiveBountyBoard, bountyId, requireTargetReached: true);
            if (!reward.Ok) return false;
            SyncSpaceBountiesToSession();

            float sovMult = ActiveSectorEvent != null ? Mathf.Max(1f, ActiveSectorEvent.SovereignBonusMultiplier) : 1f;
            float xpMult = ActiveSectorEvent != null ? Mathf.Max(1f, ActiveSectorEvent.PilotXpBonusMultiplier) : 1f;
            int totalSob = Mathf.RoundToInt(reward.SovereignsAwarded * sovMult);
            int totalXp = Mathf.RoundToInt(reward.PilotXpAwarded * xpMult);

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
                    _session.UnlockShipForgeBlueprint(reward.BlueprintIdAwarded);
                }
            }

            ClearMarkersForBounty(bountyId);

            if (IsSpaceApiOnline())
            {
                try
                {
                    EnsureSpaceMissionsApiClient().CompleteBounty(
                        ResolveSpaceApiBearerToken(), ResolveSpaceApiAccountId(), bountyId, true, elapsed, blocking: false, _ => { });
                }
                catch { /* Offline-safe */ }
            }

            OnToastMessage?.Invoke(TLocal(
                $"Contrato concluído! +{totalSob:N0} SOB · +{totalXp:N0} XP · +{reward.CrystalDustAwarded} Pó de Cristal",
                $"Contract complete! +{totalSob:N0} SOB · +{totalXp:N0} XP · +{reward.CrystalDustAwarded} Crystal Dust"));
            OnSpaceBountiesChanged?.Invoke();
            return true;
        }

        private void TickSpaceBountyEvents(float dt)
        {
            if (!_bountiesInitialized)
                EnsureSpaceBountiesInitialized(syncRemote: false);

            if (ActiveBountyBoard == null || ActiveBountyBoard.ActiveBounties == null || ActiveBountyBoard.ActiveBounties.Count == 0)
                return;

            _bountyExpiryTickAccum += dt;
            if (_bountyExpiryTickAccum >= 1.0f)
            {
                var prevActiveIds = new List<string>(ActiveBountyBoard.ActiveBounties.Count);
                for (int i = 0; i < ActiveBountyBoard.ActiveBounties.Count; i++)
                {
                    var ab = ActiveBountyBoard.ActiveBounties[i];
                    if (ab != null && !string.IsNullOrWhiteSpace(ab.BountyId))
                        prevActiveIds.Add(ab.BountyId);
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
                            ClearMarkersForBounty(pid);
                    }
                    OnToastMessage?.Invoke(TLocal(
                        $"{expired} contrato(s) espacial(is) expirou/expiraram.",
                        $"{expired} space contract(s) expired."));
                    OnSpaceBountiesChanged?.Invoke();
                }
            }

            if (_shipRoot == null || _spaceEventMarkers.Count == 0) return;
            Vector3 shipLocal = _shipRoot.transform.position - SpaceOriginOffset;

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

                if (m.VisualGo != null)
                    m.VisualGo.transform.Rotate(Vector3.up, dt * 36f, Space.Self);

                float distSq = (shipLocal - m.LocalPos).sqrMagnitude;
                if (distSq <= m.InteractionRadius * m.InteractionRadius)
                {
                    m.IsCompleted = true;
                    Vector3 worldPos = SpaceOriginOffset + m.LocalPos;
                    SpawnUniqueRingWaveVfx(worldPos, new Color(0.28f, 0.96f, 0.80f), 6f, 44f, 0.9f);
                    if (m.VisualGo != null) m.VisualGo.SetActive(false);

                    if (SpaceBountyAndEventSystem.ReportProgress(ActiveBountyBoard, m.BountyId, 1, out var updated))
                    {
                        SyncSpaceBountiesToSession();
                        if (updated.CurrentProgress >= Math.Max(1, updated.TargetCount))
                            ClaimOrCompleteBounty(updated.BountyId, out _);
                        else
                        {
                            OnToastMessage?.Invoke(TLocal(
                                $"{m.LabelPt} concluído! ({updated.CurrentProgress}/{updated.TargetCount})",
                                $"{m.LabelEn} complete! ({updated.CurrentProgress}/{updated.TargetCount})"));
                            OnSpaceBountiesChanged?.Invoke();
                        }
                    }
                }
            }
        }

        private void SpawnMarkersForBounty(SpaceBountyContract contract)
        {
            if (contract == null || _worldRoot == null) return;
            if (contract.Kind == SpaceBountyKind.CorsairHunt)
            {
                Vector3 anchor = ResolveBountyAnchorLocal(contract.SectorPlanetId);
                SpawnDynamicAlliedFleetShip("ship_anu_solar_interceptor", anchor + new Vector3(-60f, 10f, 40f), 0.95f, "ESC-BNT");
                return;
            }
            if (contract.Kind == SpaceBountyKind.ConvoyIntercept)
            {
                Vector3 anchor = ResolveBountyAnchorLocal(contract.SectorPlanetId);
                for (int i = 0; i < Math.Max(1, contract.TargetCount); i++)
                {
                    Vector3 p = anchor + new Vector3((i - 1) * 95f, ((i % 2) * 14f - 7f), 190f + i * 35f);
                    CreateSpaceEventMarker(contract, p, "Comboio Arconte", "Archon Convoy", new Color(1.00f, 0.44f, 0.20f, 0.95f), 75f);
                }
                return;
            }

            if (contract.Kind == SpaceBountyKind.DistressBeacon)
            {
                Vector3 anchor = ResolveBountyAnchorLocal(contract.SectorPlanetId);
                CreateSpaceEventMarker(contract, anchor + new Vector3(145f, 22f, 165f), "Sinal de Socorro", "Distress Beacon", new Color(0.24f, 0.98f, 0.72f, 0.95f), 95f);
                return;
            }

            if (contract.Kind == SpaceBountyKind.AnomalyScan)
            {
                Vector3 anchor = ResolveBountyAnchorLocal(contract.SectorPlanetId);
                int count = Math.Max(1, contract.TargetCount);
                for (int i = 0; i < count; i++)
                {
                    float ang = i * (Mathf.PI * 2f / count) + 0.4f;
                    Vector3 p = anchor + new Vector3(Mathf.Cos(ang) * 190f, ((i % 2) * 20f - 10f), Mathf.Sin(ang) * 190f + 120f);
                    CreateSpaceEventMarker(contract, p, $"Anomalia {i + 1}", $"Anomaly {i + 1}", new Color(0.68f, 0.36f, 1.00f, 0.95f), 90f);
                }
            }
        }

        private void CreateSpaceEventMarker(SpaceBountyContract contract, Vector3 localPos, string ptLabel, string enLabel, Color color, float radius)
        {
            if (_spaceEventsRoot == null)
            {
                var root = new GameObject("SpaceBountyEventsRoot");
                _spaceEventsRoot = root.transform;
                _spaceEventsRoot.SetParent(_worldRoot, false);
                _spaceEventsRoot.localPosition = Vector3.zero;
            }

            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = $"SpaceEvent_{contract.KindKey}_{_spaceEventMarkers.Count}";
            go.transform.SetParent(_spaceEventsRoot, false);
            go.transform.localPosition = localPos;
            go.transform.localRotation = Quaternion.Euler(45f, 0f, 45f);
            go.transform.localScale = Vector3.one * 10f;
            StripPhysicsComponents(go);

            var sh = Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("Unlit/Color") ?? Shader.Find("Sprites/Default");
            var mat = sh != null ? new Material(sh) : null;
            if (mat != null)
            {
                if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", color);
                if (mat.HasProperty("_Color")) mat.SetColor("_Color", color);
                var r = go.GetComponent<Renderer>();
                if (r != null)
                {
                    r.sharedMaterial = mat;
                    r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                    r.receiveShadows = false;
                }
            }

            string anchorBodyId = "";
            Vector3 anchorOffsetLocal = Vector3.zero;
            if (PhysicsWorld != null && !string.IsNullOrEmpty(contract.SectorPlanetId))
            {
                var anchorBody = PhysicsWorld.GetBody(contract.SectorPlanetId);
                if (anchorBody != null)
                {
                    anchorBodyId = anchorBody.BodyId ?? contract.SectorPlanetId;
                    anchorOffsetLocal = localPos - ToV3(anchorBody.Position);
                }
            }

            _spaceEventMarkers.Add(new SpaceEventWorldMarker
            {
                BountyId = contract.BountyId,
                Kind = contract.Kind,
                LabelPt = ptLabel,
                LabelEn = enLabel,
                LocalPos = localPos,
                AnchorBodyId = anchorBodyId,
                AnchorOffsetLocal = anchorOffsetLocal,
                InteractionRadius = radius,
                IsCompleted = false,
                VisualGo = go,
                OwnedMat = mat
            });
        }

        private void ClearMarkersForBounty(string bountyId)
        {
            for (int i = _spaceEventMarkers.Count - 1; i >= 0; i--)
            {
                var m = _spaceEventMarkers[i];
                if (!string.Equals(m.BountyId, bountyId, StringComparison.OrdinalIgnoreCase)) continue;
                if (m.VisualGo != null) SafeDestroy(m.VisualGo);
                if (m.OwnedMat != null) SafeDestroy(m.OwnedMat);
                _spaceEventMarkers.RemoveAt(i);
            }
        }

        private void ClearAllSpaceEventMarkers()
        {
            for (int i = _spaceEventMarkers.Count - 1; i >= 0; i--)
            {
                var m = _spaceEventMarkers[i];
                if (m == null) continue;
                if (m.VisualGo != null) SafeDestroy(m.VisualGo);
                if (m.OwnedMat != null) SafeDestroy(m.OwnedMat);
            }
            _spaceEventMarkers.Clear();
            if (_spaceEventsRoot != null)
            {
                SafeDestroy(_spaceEventsRoot.gameObject);
                _spaceEventsRoot = null;
            }
        }

        private Vector3 ResolveBountyAnchorLocal(string sectorPlanetId)
        {
            if (PhysicsWorld != null && !string.IsNullOrEmpty(sectorPlanetId))
            {
                var body = PhysicsWorld.GetBody(sectorPlanetId);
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
