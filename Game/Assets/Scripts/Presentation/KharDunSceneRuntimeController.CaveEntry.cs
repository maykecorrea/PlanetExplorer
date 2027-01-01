using System;
using PlanetDiscover.Core;
using PlanetDiscover.Core.Story;
using PlanetDiscover.Presentation.Input;
using PlanetDiscover.Presentation.UI;
using UnityEngine;

namespace PlanetDiscover.Presentation
{
    public sealed partial class KharDunSceneRuntimeController
    {
        private float _caveEntrySceneElapsed;
        private bool _caveAutoEnterNeedsExitFirst;
        private bool _caveEntryTriggeredThisScene;
        private readonly RaycastHit[] _caveClickHits = new RaycastHit[16];

        private void InitializeCaveEntryState(bool spawnedFromReturnJourney)
        {
            _caveEntrySceneElapsed = 0f;
            _caveEntryTriggeredThisScene = false;
            _caveAutoEnterNeedsExitFirst = spawnedFromReturnJourney
                || (SceneKind == KharDunSceneKind.CenarioA_CrateraDaNave && IsPendingReturnToCrashedShip);
        }

        private bool IsValeriusInLivePlayerSquad()
        {
            var squad = Session?.PlayerSquad;
            if (squad == null) return false;
            for (int i = 0; i < squad.Count; i++)
            {
                var u = squad[i];
                if (u == null) continue;
                if (string.Equals(u.UnitId, "party_valerius", StringComparison.OrdinalIgnoreCase)
                    || string.Equals(u.UnitId, PartyCompanionIds.ValeriusKorr, StringComparison.OrdinalIgnoreCase)
                    || string.Equals(u.ArcanaClassId, PartyCompanionIds.ValeriusLegendaryId, StringComparison.OrdinalIgnoreCase)
                    || (!string.IsNullOrEmpty(u.Name) && u.Name.IndexOf("Valerius", StringComparison.OrdinalIgnoreCase) >= 0))
                {
                    return true;
                }
            }
            return false;
        }

        private bool IsCenarioACaveUnlocked()
        {
            return KharDunCaveEntryRules.IsCaveUnlocked(
                Session?.Chapter01Trilogy,
                Session?.Chapter01 != null && Session.Chapter01.CaveEntranceUnlocked,
                IsValeriusInLivePlayerSquad());
        }

        private Transform FindCenarioACaveSocket()
        {
            return FindSocket("Socket_CaveEntrance_Arch")
                   ?? FindSocket("Socket_CaveEntrance_ToCenarioB")
                   ?? FindSocket("Trigger_ToCenarioB");
        }

        private float ComputeCaveEntranceDistanceXZ(Vector3 cavePos)
        {
            Vector2 caveXZ = new Vector2(cavePos.x, cavePos.z);
            float distXZ = Vector2.Distance(new Vector2(CameraFocusPoint.x, CameraFocusPoint.z), caveXZ);
            if (_heroActor != null)
            {
                float heroDistXZ = Vector2.Distance(new Vector2(_heroActor.position.x, _heroActor.position.z), caveXZ);
                distXZ = Mathf.Min(distXZ, heroDistXZ);
            }
            return distXZ;
        }

        private Vector3 ResolveVisiblePromptAnchor(Camera cam, Transform target, string targetName)
        {
            Vector3 anchor = ResolveInteractPromptAnchor(target);
            if (SceneKind == KharDunSceneKind.CenarioA_CrateraDaNave
                && KharDunCaveEntryRules.IsCaveEntranceSocketName(targetName)
                && target != null)
            {
                Vector3 outward = target.forward;
                outward.y = 0f;
                if (outward.sqrMagnitude < 0.001f)
                {
                    outward = CameraFocusPoint - target.position;
                    outward.y = 0f;
                }
                Vector3 outwardDir = outward.sqrMagnitude >= 0.001f
                    ? outward.normalized
                    : new Vector3(-0.7071f, 0f, -0.7071f);
                anchor = target.position
                    + outwardDir * KharDunCaveEntryRules.PromptAnchorForwardOffsetMeters
                    + Vector3.up * KharDunCaveEntryRules.PromptAnchorHeightOffsetMeters;
            }

            if (cam != null && InteractableVisualGuard.IsPassageName(targetName) && cam.WorldToScreenPoint(anchor).z < 0.05f)
            {
                anchor = CameraFocusPoint + Vector3.up * 2.4f;
            }

            return anchor;
        }

        private bool TryEnterCenarioBFromCenarioA(bool showLockedToast)
        {
            if (SceneKind != KharDunSceneKind.CenarioA_CrateraDaNave || Session == null)
                return false;

            if (IsPendingReturnToCrashedShip)
            {
                if (showLockedToast)
                {
                    ShowToast(LocalizationCatalog.T(
                        "A caverna desabou! Siga o caminho dourado no minimapa at\u00e9 a Nave Acidentada!",
                        "The cavern collapsed! Follow the golden minimap route back to the Crashed Ship!"));
                }
                return false;
            }

            if (MapTransitionLoadingController.IsAnyTransitioning || _caveEntryTriggeredThisScene)
                return true;

            var prog = Session.Chapter01Trilogy;
            if (prog == null) return false;

            if (!prog.CenarioBCaveUnlocked && IsCenarioACaveUnlocked())
                prog.CenarioBCaveUnlocked = true;

            if (prog.EnterCenarioB())
            {
                _caveEntryTriggeredThisScene = true;
                ClearClickMove();
                _worldCombat?.ExitEngagedCombat();
                if (Session.IsMounted)
                    Session.SetMounted(false, SceneNameB);
                Session.SynchronizeChronologicalStoryProgress();
                Session.NotifyStateChanged();
                bool started = TryEnterNextCenario();
                if (!started)
                {
                    _caveEntryTriggeredThisScene = false;
                    Debug.LogWarning("[KharDun] TryEnterNextCenario(SceneNameB) retornou false.");
                }
                return started;
            }

            if (showLockedToast)
                ShowToast("Fale com Valerius Korr ao sul da entrada antes de descer \u00e0 caverna!");

            return false;
        }

        private void TickCaveEntranceProximity(float dt, bool anyMenuOpen)
        {
            if (SceneKind != KharDunSceneKind.CenarioA_CrateraDaNave) return;

            _caveEntrySceneElapsed += Mathf.Max(0f, dt);
            Transform caveSock = FindCenarioACaveSocket();
            if (caveSock == null) return;

            float distXZ = ComputeCaveEntranceDistanceXZ(caveSock.position);
            _caveAutoEnterNeedsExitFirst = KharDunCaveEntryRules.ShouldKeepReturnExitGuard(_caveAutoEnterNeedsExitFirst, distXZ);

            bool blockedUi = anyMenuOpen || UIInputBlocker.IsModalOpen || (_balloonDialogue != null && _balloonDialogue.IsActive);
            bool heroDead = _heroAnim != null && _heroAnim.IsDead;

            if (KharDunCaveEntryRules.ShouldAutoEnterOnProximity(
                isCenarioA: true,
                IsPendingReturnToCrashedShip,
                MapTransitionLoadingController.IsAnyTransitioning || _caveEntryTriggeredThisScene,
                blockedUi,
                heroDead,
                IsHeroFlyingOnFrontier,
                IsCenarioACaveUnlocked(),
                _caveEntrySceneElapsed,
                _caveAutoEnterNeedsExitFirst,
                distXZ))
            {
                TryEnterCenarioBFromCenarioA(showLockedToast: false);
            }
        }

        private bool TryHandleCenarioACaveClick(Ray ray)
        {
            if (SceneKind != KharDunSceneKind.CenarioA_CrateraDaNave) return false;
            if (_worldCombat != null && _worldCombat.HoveredEnemyThisFrame) return false;

            int hitCount = Physics.RaycastNonAlloc(ray, _caveClickHits, 140f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Collide);
            if (hitCount <= 0) return false;

            float bestCaveDist = float.MaxValue;
            float bestEnemyDist = float.MaxValue;
            for (int i = 0; i < hitCount; i++)
            {
                var hit = _caveClickHits[i];
                var col = hit.collider;
                if (col == null) continue;
                Transform ht = col.transform;
                if (IsHeroOrPartner(ht)) continue;

                bool matchedCave = false;
                bool matchedEnemy = false;
                for (Transform t = ht; t != null; t = t.parent)
                {
                    string tn = t.name;
                    if (KharDunCaveEntryRules.IsCaveEntranceHitName(tn))
                    {
                        matchedCave = true;
                        break;
                    }
                    if (!col.isTrigger && IsCombatEnemyClickName(tn))
                    {
                        matchedEnemy = true;
                    }
                }

                if (matchedCave && hit.distance < bestCaveDist)
                    bestCaveDist = hit.distance;
                else if (matchedEnemy && hit.distance < bestEnemyDist)
                    bestEnemyDist = hit.distance;
            }

            if (bestCaveDist >= float.MaxValue || bestEnemyDist < bestCaveDist)
                return false;

            Transform caveSock = FindCenarioACaveSocket();
            if (caveSock == null) return false;

            float distXZ = ComputeCaveEntranceDistanceXZ(caveSock.position);
            if (distXZ <= KharDunCaveEntryRules.ClickEnterMaxRadiusMeters)
                return TryEnterCenarioBFromCenarioA(showLockedToast: true);

            return false;
        }

        private static bool IsCombatEnemyClickName(string objectName)
        {
            if (string.IsNullOrEmpty(objectName)) return false;
            return InteractableVisualGuard.IsCombatSocketName(objectName)
                || objectName.IndexOf("juggernaut", StringComparison.OrdinalIgnoreCase) >= 0
                || objectName.IndexOf("escorpiao", StringComparison.OrdinalIgnoreCase) >= 0
                || objectName.IndexOf("monster_", StringComparison.OrdinalIgnoreCase) >= 0;
        }
    }
}
