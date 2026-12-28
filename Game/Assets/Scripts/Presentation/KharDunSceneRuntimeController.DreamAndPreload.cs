using System.Collections.Generic;
using PlanetDiscover.Backend;
using PlanetDiscover.Core.Dream;
using PlanetDiscover.Core.Loading;
using PlanetDiscover.Core.Story;
using PlanetDiscover.Presentation.Dream;
using PlanetDiscover.Presentation.Loading;
using PlanetDiscover.Presentation.UI;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace PlanetDiscover.Presentation
{
    /// <summary>
    /// Khar-Dûn ↔ Mundo dos Sonhos (REST do acampamento, t541u) e fonte de candidatos do pré-carregamento (t547u/t548u).
    /// </summary>
    public sealed partial class KharDunSceneRuntimeController
    {
        /// <summary>Retorno exato do sonho: consumido uma vez no spawn do herói (posição + rotação de antes do Rest).</summary>
        public static DreamReturnTicket PendingDreamReturn;

        private readonly List<Transform> _preloadCampSockets = new List<Transform>(4);
        private bool _preloadCampScanDone;
        private bool _preloadRegistered;

        /// <summary>Start() de cena parqueada descartada sob o loading: não inicializa nada.</summary>
        private bool ShouldSkipInitForDiscardedPreload()
        {
            if (!LoadingPreloadDirector.SuppressSceneInitialization) return false;
            enabled = false;
            return true;
        }

        private bool TryConsumeDreamReturnPose(out Vector3 pos, out float yaw)
        {
            pos = Vector3.zero; yaw = 0f;
            var t = PendingDreamReturn;
            if (!t.IsValid) return false;
            if (!string.Equals(t.SceneName, gameObject.scene.name, System.StringComparison.Ordinal)) return false;
            PendingDreamReturn = default;
            pos = new Vector3(t.X, t.Y, t.Z);
            yaw = t.YawDegrees;
            return true;
        }

        /// <summary>Rest no acampamento: depois da cura 100% (igual a antes), o herói sonha.</summary>
        private bool TryBeginDreamFromCamp(string campSocket)
        {
            if (!Application.isPlaying || HeroTransform == null || Session == null) return false;
            if (MapTransitionLoadingController.IsAnyTransitioning || DreamWorldState.IsDreaming) return false;
            if (!DreamWorldRules.RollDreamEntry(Random.value)) return false; // t727u: 15% de chance de sonhar
            if (!Application.CanStreamedLevelBeLoaded(DreamWorldRules.SceneName)) return false;

            int crystals = DreamWorldRules.CountCollectedCrystals(Session.MainStory?.CollectedSwordFragmentNames);
            var hp = HeroTransform.position;
            float feetY = hp.y - _heroFootOffsetY;
            var ticket = DreamWorldRules.MakeTicket(gameObject.scene.name,
                MapTransitionLoadingController.ResolveDefaultMapIdForScene(gameObject.scene.name), campSocket,
                hp.x, feetY, hp.z, HeroTransform.eulerAngles.y);
            var prog = Session.Chapter01Trilogy;
            bool partner = prog != null && (prog.ValeriusKorrRecruited || prog.IsPartyMember(PartyCompanionIds.ValeriusKorr));
            SharedPhase1Session = Session;
            return DreamWorldDirector.BeginDream(Session, ticket, crystals, partner);
        }

        // ------------------------------------------------------------ pré-carregamento

        private void EnsurePreloadRegistration()
        {
            if (_preloadRegistered || !Application.isPlaying) return;
            _preloadRegistered = true;
            LoadingPreloadDirector.Ensure().RegisterSource(this, CollectPreloadCandidates);
        }

        private void UnregisterPreloadSource()
        {
            if (_preloadRegistered && LoadingPreloadDirector.Instance != null)
                LoadingPreloadDirector.Instance.UnregisterSource(this);
            _preloadRegistered = false;
        }

        private void AddCandidate(List<PreloadCandidate> into, string id, Transform sock, string scene, string mapId, float radius, bool available, bool allowSceneLoad)
        {
            if (sock == null || HeroTransform == null) return;
            var a = HeroTransform.position; var b = sock.position;
            float d = Vector2.Distance(new Vector2(a.x, a.z), new Vector2(b.x, b.z));
            into.Add(new PreloadCandidate
            {
                Id = id, SceneName = scene, MapId = mapId, Distance = d, StartRadius = radius,
                Available = available, AllowSceneLoad = allowSceneLoad
            });
        }

        private bool CollectPreloadCandidates(List<PreloadCandidate> into, out bool inHeavyCombat)
        {
            inHeavyCombat = false;
            if (this == null || !isActiveAndEnabled || HeroTransform == null || Session == null) return false;
            inHeavyCombat = (_worldCombat != null && _worldCombat.IsCombatActiveForPreload)
                            || (CutsceneVideoOverlay != null && CutsceneVideoOverlay.IsPlaying);
            var prog = Session.Chapter01Trilogy;
            bool pending = IsPendingReturnToCrashedShip;
            float r = ScenePreloadRules.ClampRadius(32f);

            switch (SceneKind)
            {
                case KharDunSceneKind.CenarioA_CrateraDaNave:
                {
                    bool caveOpen = !pending && prog != null && (prog.CenarioBCaveUnlocked || prog.ValeriusKorrRecruited);
                    AddCandidate(into, "A_cave", FindSocket("Socket_CaveEntrance_Arch") ?? FindSocket("Trigger_ToCenarioB"),
                        SceneNameB, "chapter01_khardun_cavern", r, caveOpen, true);
                    // Nave-Mãe passa por diálogo + vídeo de conserto: só o vídeo do loading é preparado (sem cena parqueada)
                    AddCandidate(into, "A_ship", FindSocket("Socket_CrashedShip"), "Scene_MotherShip_Base", "mothership_hub", r, pending, false);
                    break;
                }
                case KharDunSceneKind.CenarioB_CavernaDos4Pilares:
                    AddCandidate(into, "B_portal", FindSocket("Socket_HiddenPortal_West") ?? FindSocket("Socket_Portal_ToCenarioC"),
                        SceneNameC, "chapter01_khardun_cenarioC", r, !pending && IsHiddenPortalActive, true);
                    AddCandidate(into, "B_stairs", FindSocket("Socket_EntryStairs_CenarioB"), SceneNameA, "chapter01_khardun_crater", r, true, true);
                    break;
                case KharDunSceneKind.CenarioC_CidadeDoKoorEColosso:
                {
                    var dilemma = Session.CenarioCBossDilemma;
                    bool resolved = dilemma != null && dilemma.Phase == CenarioCBossSequencePhase.DecisionResolved;
                    bool freeExit = dilemma == null || dilemma.Phase == CenarioCBossSequencePhase.NotEntered;
                    if (resolved)
                    {
                        Transform exit = dilemma.MustBacktrackThroughEntry
                            ? FindSocket("Socket_EntryPortal_FromCenarioB")
                            : (!dilemma.DirectExitSealed ? FindSocket("Socket_CollapsingGallery_Korr") : null);
                        string exitScene = dilemma.MustBacktrackThroughEntry ? SceneNameB : SceneNameA;
                        string exitMapId = dilemma.MustBacktrackThroughEntry ? "chapter01_khardun_cavern" : "chapter01_khardun_crater";
                        AddCandidate(into, "C_exit", exit, exitScene, exitMapId, r, true, true);
                    }
                    else if (freeExit)
                    {
                        AddCandidate(into, "C_exit", FindSocket("Socket_EntryPortal_FromCenarioB"), SceneNameB, "chapter01_khardun_cavern", r, true, true);
                    }
                    break;
                }
            }

            // Fogueira/abrigo do REST → Mundo dos Sonhos: prepara só o VÍDEO do sonho dos cristais atuais.
            // A cena do sonho é quase vazia (o mundo é montado em runtime), então parqueá-la não ganharia nada.
            if (!_preloadCampScanDone)
            {
                _preloadCampScanDone = true;
                var root = GetSocketsRoot();
                if (root != null)
                    foreach (Transform c in root.transform)
                        if (c != null && IsCampRestSocket(c.name)) _preloadCampSockets.Add(c);
            }
            if (_preloadCampSockets.Count > 0 && Application.CanStreamedLevelBeLoaded(DreamWorldRules.SceneName))
            {
                int crystals = DreamWorldRules.CountCollectedCrystals(Session.MainStory?.CollectedSwordFragmentNames);
                string dreamMap = DreamWorldRules.MapIdForTier(DreamWorldRules.TierForCrystals(crystals));
                for (int i = 0; i < _preloadCampSockets.Count; i++)
                    AddCandidate(into, "camp_" + i, _preloadCampSockets[i], DreamWorldRules.SceneName, dreamMap,
                        ScenePreloadRules.CampStartRadius, !DreamWorldState.IsDreaming, false);
            }
            return true;
        }
    }
}
