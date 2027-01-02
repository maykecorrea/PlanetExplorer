using System;
using System.Collections;
using System.Collections.Generic;
using PlanetDiscover.Backend;
using PlanetDiscover.Core;
using PlanetDiscover.Core.Combat;
using PlanetDiscover.Core.Items;
using PlanetDiscover.Core.Monsters;
using PlanetDiscover.Core.Mounts;
using PlanetDiscover.Core.Navigation;
using PlanetDiscover.Core.Story;
using PlanetDiscover.Presentation.Audio;
using PlanetDiscover.Presentation.Input;
using PlanetDiscover.Presentation.Mounts;
using PlanetDiscover.Presentation.Party;
using PlanetDiscover.Presentation.UI;
using PlanetDiscover.Presentation.World;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace PlanetDiscover.Presentation
{
    public enum KharDunSceneKind
    {
        CenarioA_CrateraDaNave = 0,
        CenarioB_CavernaDos4Pilares = 1,
        CenarioC_CidadeDoKoorEColosso = 2
    }

    /// <summary>
    /// Controlador Runtime Jogável Completo embutido nas 3 cenas de Khar-Dûn (A -> B -> C):
    /// - Movimenta o Herói (WASD) sobre a grade andável real de cada mapa + parceiro Valerius Korr seguindo em A, B e C (serviço único de acompanhantes; na Nave-Mãe ele fica no posto).
    /// - Câmera Tática 3/4 (38°), rotação de 90° em 90° (Q / E) e zoom (Mouse Scroll).
    /// - HUD de Objetivo + Prompt contextual [F / ENTER] (o E gira a câmera) ao aproximar-se de Checkpoints (abre 4 Slots de Save + cura HP/MP),
    ///   Baús (abrem 1× com loot real), Valerius Korr (recrutamento), O Anão (abre Loja +50% / recompra 25%),
    ///   Placa & 4 Pilares do Enigma (materializa Ponte de Cristal ou emboscada de Monstros de Pedra),
    ///   Cristal Flutuante (acende Portal Oculto com luz forte), Encontros/Mini-Chefes (nunca renascem!) e BOSS Colosso!
    /// - Clímax Cenário C: Auto-Checkpoint na entrada do Boss -> Derrota Colosso -> Vídeo do Tremor -> Câmera Lenta 7s
    ///   (Salvar Cidade do Koor com retorno obrigatório pela entrada vs Ir Direto) -> Conclusão da Fase 1!
    /// </summary>
    public sealed partial class KharDunSceneRuntimeController : MonoBehaviour
    {
        public const string SceneNameA = "Scene_KharDun_CenarioA";
        public const string SceneNameB = "Scene_KharDun_CenarioB";
        public const string SceneNameC = "Scene_KharDun_CenarioC";

        // Sessão compartilhada entre Scene_KharDun_CenarioA -> CenarioB -> CenarioC
        public static GameSession SharedPhase1Session;

        /// <summary>
        /// Quando o herói volta pelos mapas após escapar do desabamento (Cenário C → Cenário B → Cenário A),
        /// define o portal de origem onde o herói nasce na cena anterior (consumido uma única vez no spawn).
        /// </summary>
        public static string PendingReturnSpawnSocketId;

        [Header("Identidade do Mapa")]
        public KharDunSceneKind SceneKind = KharDunSceneKind.CenarioA_CrateraDaNave;
        public int MinEnemyLevel = 1;
        public int MaxEnemyLevel = 3;
        public bool HasFirstPartnerInParty = false;

        public bool IsDarkCavernScene =>
            SceneKind == KharDunSceneKind.CenarioB_CavernaDos4Pilares ||
            SceneKind == KharDunSceneKind.CenarioC_CidadeDoKoorEColosso;

        public bool IsPendingReturnToCrashedShip =>
            Session?.CenarioCBossDilemma != null && Session.CenarioCBossDilemma.PendingReturnToCrashedShip;

        private static void ApplyCenarioAHeroRim(Transform hero)
        {
            if (hero == null) return;
            if (UnityEngine.SceneManagement.SceneManager.GetActiveScene().name != SceneNameA) return;
            KharDunMonsterReadability.ApplyHeroRim(hero.gameObject, new Color(1.0f, 0.72f, 0.45f, 1f), 0.30f);
        }

        private HD2DEnvironmentController _cachedEnvController;
        private CaveEntranceNeonGlowController _caveEntranceNeonGlow;
        private CaveEntranceNeonGlowController _hiddenPortalNeonGlow;
        private CaveEntranceNeonGlowController _cenarioCExitNeonGlow;
        private CaveEntranceNeonGlowController _cenarioBReturnStairsGlow;
        private KharDunOpenFrontierExtension _openFrontierExtension;
        private HabitatLoreShrineStation _nearestFrontierShrine;
        public KharDunOpenFrontierExtension OpenFrontierExtension => _openFrontierExtension;

        private void EnsureOpenFrontierExtension()
        {
            if (SceneKind != KharDunSceneKind.CenarioA_CrateraDaNave) return;

            float requiredFarClip = Mathf.Max(PlanetDiscover.Core.World.EndlessHorizonVistaRules.MinFarClipMeters, 6400f);
            if (TacticalCamera != null && TacticalCamera.farClipPlane < requiredFarClip)
            {
                TacticalCamera.farClipPlane = requiredFarClip;
            }

            if (_openFrontierExtension == null)
            {
                bool isEnglish = Session != null && Session.ActiveLanguage == PlanetDiscover.Core.GameLanguage.EN;
                _openFrontierExtension = KharDunOpenFrontierExtension.Attach(
                    transform,
                    Session,
                    () => _heroActor != null ? _heroActor.position : CameraFocusPoint,
                    (msg, _dur) => ShowToast(msg),
                    isEnglish);
            }

            BindOpenFrontierMinimapSource();
        }

        private void BindOpenFrontierMinimapSource()
        {
            if (_openFrontierExtension == null)
                return;

            if (SceneKind == KharDunSceneKind.CenarioA_CrateraDaNave)
            {
                _openFrontierExtension.BindFastTravel(
                    ResolveCenarioABaseCraterPosition,
                    ResolveDefaultSpawnPoint(),
                    TryFastTravelCenarioA);
                _openFrontierExtension.SetFastTravelTeleportHandler(TryFastTravelCenarioA);
            }

            if (_railMinimap == null)
                return;

            if (_openFrontierExtension.HabitatDirector != null)
                _railMinimap.SetHabitatMapSource(_openFrontierExtension.HabitatDirector);

            if (SceneKind == KharDunSceneKind.CenarioA_CrateraDaNave)
                _railMinimap.SetFastTravelSource(_openFrontierExtension);
        }

        private Vector3 ResolveCenarioABaseCraterPosition()
        {
            Vector3 defaultSpawn = ResolveDefaultSpawnPoint();
            if (SceneKind == KharDunSceneKind.CenarioA_CrateraDaNave && _gridA != null
                && HeroRuntimeSpawnAndLocomotion.SnapToNearestWalkable(defaultSpawn, IsWorldPointStandable, out Vector3 valid, out float gridY))
            {
                return new Vector3(valid.x, gridY, valid.z);
            }
            return defaultSpawn;
        }

        private string ResolveCenarioAFastTravelLabel(string checkpointId, bool isEnglish)
        {
            if (string.Equals(checkpointId, KharDunOpenFrontierExtension.BaseCraterCheckpointId, StringComparison.OrdinalIgnoreCase))
                return isEnglish ? "Crater Base" : "Base da Cratera";

            var habitats = KharDunOpenFrontierWorldData.GetPlanetaryHabitats();
            if (habitats != null)
            {
                for (int i = 0; i < habitats.Count; i++)
                {
                    var h = habitats[i];
                    if (h != null && string.Equals(h.Id, checkpointId, StringComparison.OrdinalIgnoreCase))
                        return h.GetName(isEnglish);
                }
            }

            return checkpointId;
        }

        private void PlaceFrontierCompanionBesideHero(Transform companion, float footOffsetY, float offsetX, float offsetZ)
        {
            if (companion == null || _heroActor == null) return;
            float cx = _heroActor.position.x + offsetX;
            float cz = _heroActor.position.z + offsetZ;
            if (!KharDunOpenFrontierWorldData.IsInsideFrontierBounds(cx, cz))
            {
                cx = _heroActor.position.x;
                cz = _heroActor.position.z;
            }
            float cy = KharDunOpenFrontierWorldData.SampleFrontierTerrainY(cx, cz);
            float realY = HeroRuntimeSpawnAndLocomotion.SampleGroundY(new Vector3(cx, cy, cz), cy, companion, _heroActor);
            companion.position = new Vector3(cx, realY + footOffsetY, cz);
            Vector3 face = _heroActor.position - companion.position;
            face.y = 0f;
            if (face.sqrMagnitude > 0.0001f)
                companion.rotation = Quaternion.LookRotation(face.normalized, Vector3.up);
        }

        private bool TryFastTravelCenarioA(string checkpointId, Vector3 targetWorldPos)
        {
            if (SceneKind != KharDunSceneKind.CenarioA_CrateraDaNave)
                return false;
            if (_heroActor == null || string.IsNullOrEmpty(checkpointId))
                return false;
            if (float.IsNaN(targetWorldPos.x) || float.IsNaN(targetWorldPos.y) || float.IsNaN(targetWorldPos.z)
                || float.IsInfinity(targetWorldPos.x) || float.IsInfinity(targetWorldPos.y) || float.IsInfinity(targetWorldPos.z))
                return false;

            bool isEnglish = (Session != null ? Session.ActiveLanguage : GameSettingsManager.CurrentLanguage)
                == PlanetDiscover.Core.GameLanguage.EN;

            if (_worldCombat != null && (_worldCombat.IsInCombat || _worldCombat.HasLiveTarget))
            {
                ShowToast(isEnglish
                    ? "Fast travel is unavailable during active combat."
                    : "Viagem rápida indisponível durante combate ativo.");
                return false;
            }

            bool inCutscene = MapTransitionLoadingController.IsAnyTransitioning
                || (CutsceneVideoOverlay != null && CutsceneVideoOverlay.IsPlaying)
                || (SlowMoDilemmaOverlay != null && SlowMoDilemmaOverlay.IsActive)
                || (_knightIntro != null && _knightIntro.IsBlockingInput)
                || (_balloonDialogue != null && _balloonDialogue.IsActive);
            if (inCutscene)
            {
                ShowToast(isEnglish
                    ? "Fast travel is unavailable during a cutscene."
                    : "Viagem rápida indisponível durante a cena.");
                return false;
            }

            bool insideCore = KharDunOpenFrontierWorldData.IsInsideCoreCenarioA(targetWorldPos.x, targetWorldPos.z, 0f);
            Vector3 finalPos;
            float realGroundY;

            if (insideCore)
            {
                Vector3 validPos = targetWorldPos;
                float gridY = targetWorldPos.y;
                if (!HeroRuntimeSpawnAndLocomotion.SnapToNearestWalkable(targetWorldPos, IsWorldPointStandable, out validPos, out gridY))
                {
                    Vector3 fallback = ResolveDefaultSpawnPoint();
                    if (!HeroRuntimeSpawnAndLocomotion.SnapToNearestWalkable(fallback, IsWorldPointStandable, out validPos, out gridY))
                    {
                        validPos = fallback;
                        gridY = fallback.y;
                    }
                }
                realGroundY = SampleGroundYFromAbove(validPos, gridY, _heroActor, _partnerActor);
                finalPos = new Vector3(validPos.x, realGroundY, validPos.z);
            }
            else
            {
                if (!KharDunOpenFrontierWorldData.IsInsideFrontierBounds(targetWorldPos.x, targetWorldPos.z))
                    return false;
                float frontierY = KharDunOpenFrontierWorldData.SampleFrontierTerrainY(targetWorldPos.x, targetWorldPos.z);
                realGroundY = HeroRuntimeSpawnAndLocomotion.SampleGroundY(
                    new Vector3(targetWorldPos.x, frontierY, targetWorldPos.z),
                    frontierY,
                    _heroActor,
                    _partnerActor);
                finalPos = new Vector3(targetWorldPos.x, realGroundY, targetWorldPos.z);
            }

            ClearClickMove();
            _clickStuckTimer = 0f;
            LastHeroVelocity = Vector3.zero;
            _heroJumpOffsetY = 0f;
            _heroJumpVelocityY = 0f;
            _currentHeroGroundY = realGroundY;
            CameraFocusPoint = finalPos;
            _heroActor.position = new Vector3(finalPos.x, realGroundY + _heroFootOffsetY, finalPos.z);

            if (insideCore)
            {
                NotifyCompanionsHeroRelocated(CompanionRelocateReason.Teleport);
            }
            else
            {
                PlaceFrontierCompanionBesideHero(_partnerActor, _partnerFootOffsetY, -1.8f, -1.5f);
                PlaceFrontierCompanionBesideHero(_extraAllyActor, _extraAllyFootOffsetY, 1.8f, -1.5f);
                _extraAllyVy = 0f;
                _fallbackPartnerVy = 0f;
                _petController?.NotifyHeroTeleported();
            }

            _smartYawOffsetDeg = 0f;
            _smartPitchLiftDeg = 0f;
            _collisionDistance = float.NaN;
            ApplyCameraTransform(immediate: true);

            _openFrontierExtension?.HabitatDirector?.ForceEvaluateNow(snapFog: false);

            string destLabel = ResolveCenarioAFastTravelLabel(checkpointId, isEnglish);
            ShowToast(isEnglish
                ? $"[FAST TRAVEL] {destLabel}"
                : $"[VIAGEM RÁPIDA] {destLabel}");
            return true;
        }
        private Transform _cenarioAReturnDwarfActor;
        private bool _crashedShipReturnSequenceActive;
        private Vector3 _cameraVisualFocusPoint;
        private bool _cameraVisualFocusInitialized;
        private float _cameraSpiritGlideT = 1f;
        private Vector3 _cameraSpiritFromPos;
        private GameObject _cameraSpiritOrbGo;
        private TrailRenderer _cameraSpiritOrbTrail;
        private GameObject _cameraSpiritRingGo;
        private LineRenderer _cameraSpiritRingLine;
        private float _cameraSpiritRingTimer;
        private bool _cameraSpiritArrivalTriggered;
        private Transform _cenarioBHiddenDoorRoot;
        private Transform _cenarioBHiddenDoorLeftLeaf;
        private Transform _cenarioBHiddenDoorRightLeaf;
        private Transform _cenarioBHiddenDoorRuneSeal;
        private bool _cenarioBHiddenDoorTargetOpen;
        private float _cenarioBHiddenDoorOpenProgress;

        private void EnsureCaveEntranceNeonGlow()
        {
            if (SceneKind == KharDunSceneKind.CenarioA_CrateraDaNave)
            {
                Transform caveSocket = FindSocket("Socket_CaveEntrance_Arch") ?? FindSocket("Trigger_ToCenarioB");
                if (caveSocket == null) return;
                var prog = Session?.Chapter01Trilogy;
                bool unlocked = prog != null &&
                    (prog.CenarioBCaveUnlocked || prog.ValeriusKorrRecruited || prog.IsPartyMember(PartyCompanionIds.ValeriusKorr));
                _caveEntranceNeonGlow = CaveEntranceNeonGlowController.EnsureOnCaveSocket(caveSocket, unlocked);
                return;
            }

            if (SceneKind == KharDunSceneKind.CenarioB_CavernaDos4Pilares)
            {
                EnsureCenarioBCrystalClickCollider();
                bool portalOpen = Session?.Chapter01Trilogy != null && Session.Chapter01Trilogy.CenarioBHiddenPortalActive;
                SyncCenarioBHiddenDoorAndAura(portalOpen, snapIfAlreadyOpen: true);
                Transform stairsSock = FindSocket("Socket_EntryStairs_CenarioB");
                if (stairsSock != null)
                {
                    Vector3 exitOutward = ResolveOutwardDirectionFromPortal(stairsSock);
                    _cenarioBReturnStairsGlow = CaveEntranceNeonGlowController.EnsureDaylightCaveExit(stairsSock, exitOutward);
                }
                return;
            }

            if (SceneKind == KharDunSceneKind.CenarioC_CidadeDoKoorEColosso)
            {
                SyncCenarioCOpenCaveDoorsAura();
            }
        }

        private void EnsureCenarioBCrystalClickCollider()
        {
            if (SceneKind != KharDunSceneKind.CenarioB_CavernaDos4Pilares) return;
            Transform crystalSocket = FindSocket("Socket_FloatingCrystal_Pedestal") ?? FindSocket("Socket_CrystalPedestal");
            if (crystalSocket != null && crystalSocket.GetComponent<Collider>() == null)
            {
                var sc = crystalSocket.gameObject.AddComponent<SphereCollider>();
                sc.isTrigger = true;
                sc.center = new Vector3(0f, 2.2f, 0f);
                sc.radius = 2.4f;
            }
            var crystalObj = FindFloatingCrystalObject();
            if (crystalObj != null && crystalObj.GetComponentInChildren<Collider>(true) == null)
            {
                var sc = crystalObj.AddComponent<SphereCollider>();
                sc.isTrigger = true;
                sc.radius = 1.6f;
            }
        }

        private static GameObject FindFloatingCrystalObject()
        {
            var direct = GameObject.Find("cristal_destino_01");
            if (direct != null) return direct;
            foreach (var tr in FindObjectsByType<Transform>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                if (tr == null) continue;
                if (tr.name.IndexOf("cristal_destino_01", StringComparison.OrdinalIgnoreCase) >= 0)
                    return tr.gameObject;
            }
            return null;
        }

        private void SyncCenarioBFloatingCrystalVisibility(bool collected)
        {
            var crystalObj = FindFloatingCrystalObject();
            if (crystalObj != null && crystalObj.activeSelf == collected)
                crystalObj.SetActive(!collected);
            var mainLight = GameObject.Find("Light_FloatingCrystal_Main");
            if (mainLight != null && mainLight.activeSelf == collected)
                mainLight.SetActive(!collected);
        }

        private Vector3 ResolveOutwardDirectionFromPortal(Transform portalSocket)
        {
            if (portalSocket == null) return Vector3.right;
            Transform reference = FindSocket("Socket_FloatingCrystal_Pedestal")
                                  ?? FindSocket("Socket_FloorInscription_Tablet")
                                  ?? FindSocket("Socket_FloorInscriptionTablet");
            if (reference != null)
            {
                Vector3 toCenter = reference.position - portalSocket.position;
                toCenter.y = 0f;
                if (toCenter.sqrMagnitude > 0.25f)
                    return toCenter.normalized;
            }
            Vector3 fwd = portalSocket.forward;
            fwd.y = 0f;
            return fwd.sqrMagnitude > 0.01f ? fwd.normalized : Vector3.right;
        }

        // Dimensões exatas calibradas pela cavidade interna de cave_entrance_arch_khardun (escala 4.027):
        // vão interno x ∈ [-0.8..+1.0], y ∈ [0.2..2.55], pilares laterais z ≈ +1.9..+2.3, fundo da boca z ≈ -0.7.
        // A porta fica totalmente recuada em z = +0.62, sem jamais vazar para fora do arco ou do topo da rocha.
        public const float HiddenDoorCenterX = 0.10f;
        public const float HiddenDoorLeafWidth = 1.22f;
        public const float HiddenDoorLeafHeight = 2.72f;
        public const float HiddenDoorLeafDepth = 0.42f;
        private const float HiddenDoorLeafCenterY = 1.38f;
        private const float HiddenDoorLocalZ = 0.62f;
        private const float HiddenDoorClosedHalfOffsetX = 0.62f;

        private void EnsureCenarioBHiddenDoorVisual(Transform portalSocket, Vector3 outwardDir)
        {
            if (portalSocket == null || _cenarioBHiddenDoorRoot != null) return;
            var existing = portalSocket.Find("CaveDoorSeal_HiddenPortal");
            if (existing != null)
            {
                _cenarioBHiddenDoorRoot = existing;
                _cenarioBHiddenDoorLeftLeaf = existing.Find("DoorLeaf_Left");
                _cenarioBHiddenDoorRightLeaf = existing.Find("DoorLeaf_Right");
                _cenarioBHiddenDoorRuneSeal = existing.Find("DoorRuneSeal");
                return;
            }

            var root = new GameObject("CaveDoorSeal_HiddenPortal");
            root.transform.SetParent(portalSocket, false);
            root.transform.localPosition = Vector3.zero;
            root.transform.rotation = Quaternion.LookRotation(outwardDir, Vector3.up);
            _cenarioBHiddenDoorRoot = root.transform;

            Shader sh = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");

            // Pedra vulcânica PBR real de Khar-Dûn (sem emissão roxa chapada cobrindo toda a porta!)
            var stoneMat = new Material(sh) { name = "Mat_CaveDoorSeal_VolcanicStone" };
            var stoneAlbedo = Resources.Load<Texture2D>("Textures/KharDun/cave_wall_straight_01_albedo")
                              ?? Resources.Load<Texture2D>("Textures/KharDun/cave_entrance_arch_khardun_albedo");
            var stoneNormal = Resources.Load<Texture2D>("Textures/KharDun/cave_wall_straight_01_normal")
                              ?? Resources.Load<Texture2D>("Textures/KharDun/cave_entrance_arch_khardun_normal");
            Color stoneCol = stoneAlbedo != null
                ? new Color(0.46f, 0.50f, 0.60f, 1f)
                : new Color(0.16f, 0.18f, 0.24f, 1f);
            if (stoneAlbedo != null)
            {
                if (stoneMat.HasProperty("_BaseMap"))
                {
                    stoneMat.SetTexture("_BaseMap", stoneAlbedo);
                    stoneMat.SetTextureScale("_BaseMap", new Vector2(1.1f, 1.5f));
                }
                if (stoneMat.HasProperty("_MainTex"))
                {
                    stoneMat.SetTexture("_MainTex", stoneAlbedo);
                    stoneMat.SetTextureScale("_MainTex", new Vector2(1.1f, 1.5f));
                }
            }
            if (stoneNormal != null && stoneMat.HasProperty("_BumpMap"))
            {
                stoneMat.SetTexture("_BumpMap", stoneNormal);
                if (stoneMat.HasProperty("_BumpScale")) stoneMat.SetFloat("_BumpScale", 1.15f);
                stoneMat.EnableKeyword("_NORMALMAP");
            }
            if (stoneMat.HasProperty("_BaseColor")) stoneMat.SetColor("_BaseColor", stoneCol);
            if (stoneMat.HasProperty("_Color")) stoneMat.SetColor("_Color", stoneCol);
            if (stoneMat.HasProperty("_Smoothness")) stoneMat.SetFloat("_Smoothness", 0.20f);
            if (stoneMat.HasProperty("_Metallic")) stoneMat.SetFloat("_Metallic", 0.08f);
            if (stoneMat.HasProperty("_EmissionColor"))
            {
                stoneMat.DisableKeyword("_EMISSION");
                stoneMat.SetColor("_EmissionColor", Color.black);
            }

            // Friso metálico-obsidiana escuro para esculpir a moldura e a tranca das duas folhas
            var trimMat = new Material(sh) { name = "Mat_CaveDoorSeal_ObsidianTrim" };
            Color trimCol = new Color(0.13f, 0.14f, 0.19f, 1f);
            if (trimMat.HasProperty("_BaseColor")) trimMat.SetColor("_BaseColor", trimCol);
            if (trimMat.HasProperty("_Color")) trimMat.SetColor("_Color", trimCol);
            if (trimMat.HasProperty("_Smoothness")) trimMat.SetFloat("_Smoothness", 0.42f);
            if (trimMat.HasProperty("_Metallic")) trimMat.SetFloat("_Metallic", 0.48f);

            // Fenda fina de energia violeta-carmesim apenas na junta central onde as duas folhas se separam
            var seamMat = new Material(sh) { name = "Mat_CaveDoorSeal_ArcaneSeam" };
            Color seamCol = new Color(0.28f, 0.08f, 0.44f, 1f);
            if (seamMat.HasProperty("_BaseColor")) seamMat.SetColor("_BaseColor", seamCol);
            if (seamMat.HasProperty("_Color")) seamMat.SetColor("_Color", seamCol);
            if (seamMat.HasProperty("_EmissionColor"))
            {
                seamMat.EnableKeyword("_EMISSION");
                seamMat.SetColor("_EmissionColor", new Color(0.75f, 0.16f, 1.15f, 1f));
            }

            _cenarioBHiddenDoorLeftLeaf = CreateDoorLeaf(
                root.transform, "DoorLeaf_Left",
                new Vector3(HiddenDoorCenterX - HiddenDoorClosedHalfOffsetX, HiddenDoorLeafCenterY, HiddenDoorLocalZ),
                isLeftLeaf: true, stoneMat, trimMat, seamMat);

            _cenarioBHiddenDoorRightLeaf = CreateDoorLeaf(
                root.transform, "DoorLeaf_Right",
                new Vector3(HiddenDoorCenterX + HiddenDoorClosedHalfOffsetX, HiddenDoorLeafCenterY, HiddenDoorLocalZ),
                isLeftLeaf: false, stoneMat, trimMat, seamMat);

            _cenarioBHiddenDoorRuneSeal = CreateDoorRuneSeal(
                root.transform,
                new Vector3(HiddenDoorCenterX, HiddenDoorLeafCenterY + 0.04f, HiddenDoorLocalZ + HiddenDoorLeafDepth * 0.5f + 0.05f));
        }

        private static Transform CreateDoorLeaf(
            Transform parent,
            string leafName,
            Vector3 localPos,
            bool isLeftLeaf,
            Material stoneMat,
            Material trimMat,
            Material seamMat)
        {
            var leafRoot = new GameObject(leafName);
            leafRoot.transform.SetParent(parent, false);
            leafRoot.transform.localPosition = localPos;
            leafRoot.transform.localRotation = Quaternion.identity;
            leafRoot.transform.localScale = Vector3.one;

            var hitCol = leafRoot.AddComponent<BoxCollider>();
            hitCol.size = new Vector3(HiddenDoorLeafWidth, HiddenDoorLeafHeight, HiddenDoorLeafDepth);
            hitCol.isTrigger = true; // clique funciona sem travar navegação quando abrir

            // Laje principal de pedra vulcânica encaixada dentro do vão do arco
            CreateDoorVisualBox(leafRoot.transform, "LeafSlab",
                Vector3.zero,
                new Vector3(HiddenDoorLeafWidth - 0.02f, HiddenDoorLeafHeight, HiddenDoorLeafDepth),
                stoneMat);

            float frontZ = HiddenDoorLeafDepth * 0.5f + 0.015f;
            float innerSign = isLeftLeaf ? 1f : -1f;

            // Frisos esculpidos (superior, inferior e travessa central de tranca)
            CreateDoorVisualBox(leafRoot.transform, "TrimTop",
                new Vector3(0f, HiddenDoorLeafHeight * 0.5f - 0.14f, frontZ),
                new Vector3(HiddenDoorLeafWidth - 0.04f, 0.16f, 0.06f),
                trimMat);
            CreateDoorVisualBox(leafRoot.transform, "TrimBottom",
                new Vector3(0f, -HiddenDoorLeafHeight * 0.5f + 0.14f, frontZ),
                new Vector3(HiddenDoorLeafWidth - 0.04f, 0.18f, 0.06f),
                trimMat);
            CreateDoorVisualBox(leafRoot.transform, "LockBar",
                new Vector3(0f, 0.04f, frontZ + 0.01f),
                new Vector3(HiddenDoorLeafWidth - 0.08f, 0.14f, 0.07f),
                trimMat);
            CreateDoorVisualBox(leafRoot.transform, "InnerFrame",
                new Vector3(innerSign * (HiddenDoorLeafWidth * 0.5f - 0.07f), 0f, frontZ),
                new Vector3(0.09f, HiddenDoorLeafHeight - 0.16f, 0.06f),
                trimMat);

            // Fenda fina brilhante exatamente na borda de encontro das duas folhas
            CreateDoorVisualBox(leafRoot.transform, "SeamGlow",
                new Vector3(innerSign * (HiddenDoorLeafWidth * 0.5f - 0.01f), 0f, frontZ + 0.015f),
                new Vector3(0.025f, HiddenDoorLeafHeight - 0.24f, 0.035f),
                seamMat);

            return leafRoot.transform;
        }

        private static void CreateDoorVisualBox(Transform parent, string partName, Vector3 localPos, Vector3 localScale, Material mat)
        {
            var box = GameObject.CreatePrimitive(PrimitiveType.Cube);
            box.name = partName;
            box.transform.SetParent(parent, false);
            box.transform.localPosition = localPos;
            box.transform.localRotation = Quaternion.identity;
            box.transform.localScale = localScale;
            var col = box.GetComponent<Collider>();
            if (col != null)
            {
                if (Application.isPlaying) Destroy(col);
                else DestroyImmediate(col);
            }
            var mr = box.GetComponent<MeshRenderer>();
            if (mr != null) mr.sharedMaterial = mat;
        }

        private static Transform CreateDoorRuneSeal(Transform parent, Vector3 localPos)
        {
            var mesh = VfxObjectPoolAndLibrary.GetMesh(VfxMeshKind.GroundDisc);
            var mat = VfxObjectPoolAndLibrary.GetTemplateMaterial(VfxShaderKind.GroundRuneDecal);
            if (mesh == null || mat == null) return null;

            var go = new GameObject("DoorRuneSeal");
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localRotation = Quaternion.Euler(90f, 0f, 0f) * VfxMeshBasis.CorrectionRotation(VfxMeshKind.GroundDisc);
            go.transform.localScale = Vector3.one * 0.62f;

            var mf = go.AddComponent<MeshFilter>();
            mf.sharedMesh = mesh;
            var mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = mat;
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            mr.receiveShadows = false;

            var mpb = new MaterialPropertyBlock();
            var tMain = VfxObjectPoolAndLibrary.GetTexture(VfxTextureKind.AnuCircle);
            var tNoise = VfxObjectPoolAndLibrary.GetTexture(VfxTextureKind.FluidWisps);
            if (tMain != null) mpb.SetTexture("_MainTex", tMain);
            if (tNoise != null) mpb.SetTexture("_NoiseTex", tNoise);
            Color col = new Color(0.76f, 0.22f, 1.00f, 0.85f);
            mpb.SetColor("_Color", col);
            mpb.SetColor("_AccentColor", new Color(1.00f, 0.28f, 0.62f, 1f));
            mpb.SetFloat("_EmissionPower", 1.45f);
            mpb.SetFloat("_Alpha", 0.28f);
            mpb.SetFloat("_SpinSpeed", 0.35f);
            mr.SetPropertyBlock(mpb);
            return go.transform;
        }

        public void SyncCenarioBHiddenDoorAndAura(bool isOpen, bool snapIfAlreadyOpen = false)
        {
            Transform portalSocket = FindSocket("Socket_HiddenPortal_West")
                                     ?? FindSocket("Socket_Portal_ToCenarioC")
                                     ?? FindSocket("Trigger_ToCenarioC");
            if (portalSocket == null) return;

            Vector3 outward = ResolveOutwardDirectionFromPortal(portalSocket);
            EnsureCenarioBHiddenDoorVisual(portalSocket, outward);
            _cenarioBHiddenDoorTargetOpen = isOpen;

            if (isOpen)
            {
                if (snapIfAlreadyOpen || !Application.isPlaying)
                    _cenarioBHiddenDoorOpenProgress = 1f;
                ApplyHiddenDoorLeafPositions(_cenarioBHiddenDoorOpenProgress);
                _hiddenPortalNeonGlow = CaveEntranceNeonGlowController.EnsureOnCaveDoor(portalSocket, unlockedBoost: true, outwardWorldDir: outward);
                if (HiddenPortalStrongLight != null)
                    HiddenPortalStrongLight.SetActive(false); // aura roxa/vermelha unificada substitui luz antiga
            }
            else
            {
                _cenarioBHiddenDoorOpenProgress = 0f;
                ApplyHiddenDoorLeafPositions(0f);
                if (_hiddenPortalNeonGlow != null && _hiddenPortalNeonGlow.gameObject.activeSelf)
                    _hiddenPortalNeonGlow.gameObject.SetActive(false);
            }
        }

        private void ApplyHiddenDoorLeafPositions(float openT)
        {
            float eased = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(openT));
            float slideOffset = eased * 1.15f;
            float sinkOffset = eased * 0.18f;
            bool leavesVisible = openT < 0.995f;
            bool sealVisible = openT < 0.08f;

            if (_cenarioBHiddenDoorLeftLeaf != null)
            {
                _cenarioBHiddenDoorLeftLeaf.localPosition = new Vector3(
                    HiddenDoorCenterX - HiddenDoorClosedHalfOffsetX - slideOffset,
                    HiddenDoorLeafCenterY - sinkOffset,
                    HiddenDoorLocalZ);
                if (_cenarioBHiddenDoorLeftLeaf.gameObject.activeSelf != leavesVisible)
                    _cenarioBHiddenDoorLeftLeaf.gameObject.SetActive(leavesVisible);
            }
            if (_cenarioBHiddenDoorRightLeaf != null)
            {
                _cenarioBHiddenDoorRightLeaf.localPosition = new Vector3(
                    HiddenDoorCenterX + HiddenDoorClosedHalfOffsetX + slideOffset,
                    HiddenDoorLeafCenterY - sinkOffset,
                    HiddenDoorLocalZ);
                if (_cenarioBHiddenDoorRightLeaf.gameObject.activeSelf != leavesVisible)
                    _cenarioBHiddenDoorRightLeaf.gameObject.SetActive(leavesVisible);
            }
            if (_cenarioBHiddenDoorRuneSeal != null && _cenarioBHiddenDoorRuneSeal.gameObject.activeSelf != sealVisible)
                _cenarioBHiddenDoorRuneSeal.gameObject.SetActive(sealVisible);
        }

        private void TickHiddenCaveDoorAnimation(float dt)
        {
            if (SceneKind != KharDunSceneKind.CenarioB_CavernaDos4Pilares) return;
            float target = _cenarioBHiddenDoorTargetOpen ? 1f : 0f;
            if (Mathf.Abs(_cenarioBHiddenDoorOpenProgress - target) <= 0.0005f) return;
            _cenarioBHiddenDoorOpenProgress = Mathf.MoveTowards(_cenarioBHiddenDoorOpenProgress, target, dt / 1.55f);
            ApplyHiddenDoorLeafPositions(_cenarioBHiddenDoorOpenProgress);
        }

        private void SyncCenarioCOpenCaveDoorsAura()
        {
            if (SceneKind != KharDunSceneKind.CenarioC_CidadeDoKoorEColosso) return;
            var dilemma = Session?.CenarioCBossDilemma;
            bool freeExit = dilemma == null || dilemma.Phase == CenarioCBossSequencePhase.NotEntered;
            bool resolved = dilemma != null && dilemma.Phase == CenarioCBossSequencePhase.DecisionResolved;
            if (!freeExit && !resolved) return;

            Transform exitSock = (freeExit || dilemma.MustBacktrackThroughEntry)
                ? FindSocket("Socket_EntryPortal_FromCenarioB")
                : (!dilemma.DirectExitSealed ? FindSocket("Socket_CollapsingGallery_Korr") : null);
            if (exitSock == null) return;

            Vector3 outward = HeroTransform != null
                ? (HeroTransform.position - exitSock.position)
                : exitSock.forward;
            outward.y = 0f;
            if (outward.sqrMagnitude < 0.01f) outward = Vector3.forward;
            _cenarioCExitNeonGlow = CaveEntranceNeonGlowController.EnsureOnCaveDoor(exitSock, unlockedBoost: true, outwardWorldDir: outward.normalized);
        }

        private void PlayCenarioBCrystalGreenCutscene()
        {
            if (CutsceneVideoOverlay == null)
                CutsceneVideoOverlay = GetComponent<CutsceneVideoOverlayController>() ?? gameObject.AddComponent<CutsceneVideoOverlayController>();

            void OnCrystalVideoDone(StoryCutsceneOutcome _)
            {
                SyncSceneVisualsWithProgress();
                ShowToast("CRISTAL COLETADO! A porta da caverna à frente se abriu com aura roxa e vermelha — siga para o Cenário C!");
            }

            if (CutsceneVideoOverlay != null && !CutsceneVideoOverlay.IsPlaying)
            {
                CutsceneVideoOverlay.TryPlayStoryCutscene(
                    CutsceneVideoOverlayController.Chapter01CenarioBCrystalVideoRelativePath,
                    OnCrystalVideoDone,
                    hideHud: true);
            }
            else
            {
                OnCrystalVideoDone(StoryCutsceneOutcome.MissingFile);
            }
        }

        public void EnsureDarkCavernRuntimeAtmosphere()
        {
            if (!IsDarkCavernScene) return;
            if (_cachedEnvController == null)
                _cachedEnvController = FindFirstObjectByType<HD2DEnvironmentController>();
            // Ambiente Fase 1 (KharDunPhase1EnvironmentPass): se a cena tem clima por zona, ele é a fonte da verdade
            // do sol/ambiente/neblina/pós. O HD2D continua só para lanterna do herói + névoa/esporos.
            var zoneAtmo = FindFirstObjectByType<KharDunZoneAtmosphere>();
            if (_cachedEnvController == null)
            {
                var envGo = new GameObject("KharDun_DarkCavernAtmosphere");
                _cachedEnvController = envGo.AddComponent<HD2DEnvironmentController>();
                // Evita que o HD2D pegue uma luz pontual qualquer como "sol" (FindFirstObjectByType<Light>).
                if (zoneAtmo != null && zoneAtmo.Sun != null) _cachedEnvController.SunLight = zoneAtmo.Sun;
                _cachedEnvController.EnsureSetup();
            }
            else if (zoneAtmo != null && zoneAtmo.Sun != null)
            {
                _cachedEnvController.SunLight = zoneAtmo.Sun;
            }
            Vector3 focus = _heroActor != null ? _heroActor.position : CameraFocusPoint;
            _cachedEnvController.UpdateAtmosphere(0.05f, PlanetDiscover.Core.World.PlanetBiome.Volcanic, false, false, false,
                isDarkCavern: true, planetId: "planet_khardun", heroFocusWorldPos: focus);

            if (zoneAtmo != null && zoneAtmo.isActiveAndEnabled)
            {
                zoneAtmo.SnapToFocus();
                return;
            }

            // Preserva a legibilidade tática AAA das cavernas grandes de Khar-Dûn B/C (câmera a 24–28m):
            // mantém lanterna do herói + névoa/esporos da Energia Escura ativos, sem esmagar luz/neblina em breu total!
            bool isCenarioB = SceneKind == KharDunSceneKind.CenarioB_CavernaDos4Pilares;
            if (_cachedEnvController.SunLight != null)
            {
                _cachedEnvController.SunLight.color = isCenarioB
                    ? new Color(0.70f, 0.84f, 1.0f)
                    : new Color(0.88f, 0.78f, 0.90f);
                _cachedEnvController.SunLight.intensity = isCenarioB ? 1.12f : 1.15f;
                _cachedEnvController.SunLight.shadowStrength = 0.72f;
            }

            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = isCenarioB
                ? new Color(0.22f, 0.28f, 0.42f)
                : new Color(0.24f, 0.20f, 0.30f);
            RenderSettings.ambientEquatorColor = isCenarioB
                ? new Color(0.15f, 0.19f, 0.30f)
                : new Color(0.18f, 0.14f, 0.21f);
            RenderSettings.ambientGroundColor = isCenarioB
                ? new Color(0.08f, 0.10f, 0.16f)
                : new Color(0.09f, 0.07f, 0.11f);
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.ExponentialSquared;
            RenderSettings.fogColor = isCenarioB
                ? new Color(0.038f, 0.055f, 0.105f)
                : new Color(0.050f, 0.036f, 0.072f);
            RenderSettings.fogDensity = isCenarioB ? 0.0036f : 0.0034f;

            var volumes = FindObjectsByType<Volume>(FindObjectsSortMode.None);
            for (int i = 0; i < volumes.Length; i++)
            {
                var vol = volumes[i];
                if (vol == null) continue;
                var profile = vol.profile != null ? vol.profile : vol.sharedProfile;
                if (profile == null) continue;

                if (profile.TryGet(out ColorAdjustments adj))
                {
                    adj.postExposure.Override(EnchantedLookRules.CavePostExposure);
                    adj.saturation.Override(EnchantedLookRules.CaveSaturation);
                    adj.contrast.Override(EnchantedLookRules.CaveContrast);
                    adj.colorFilter.Override(EnchantedLookRules.CaveColorFilter);
                }
                if (profile.TryGet(out Vignette vig))
                {
                    vig.intensity.Override(0.18f);
                }
            }
        }

        [Header("Câmera Tática 3/4 (Seção 6)")]
        public Camera TacticalCamera;
        public Vector3 CameraFocusPoint;
        // Preset padrão (t666u): atrás do herói, levemente acima, horizonte à vista. Ver CameraDefaultPreset.
        public float CameraPitchDegrees = CameraDefaultPreset.PitchDegrees;
        public float CameraDistance = CameraDefaultPreset.Distance;
        public float MinCameraDistance = CameraOrbitRules.MinFreeZoomDistance;
        public float MaxCameraDistance = CameraOrbitRules.MaxFreeZoomDistance;
        // 7,0 m/s: a corrida de espada e escudo do Príncipe/Princesa casa com o chão a ~1,5x (medido no Blender);
        // a 9,5 m/s o pé patinava ~40% (precisaria 2,1x). Sprint (×1,38 = 9,7 m/s) usa o clip "Running" a ~1,3x.
        public float HeroMoveSpeed = 5.4f;
        /// <summary>Multiplicador de status sobre a velocidade do herói (1 = normal). Definido a cada frame pelo controlador de combate.</summary>
        public float HeroStatusMoveMultiplier = 1f;

        /// <summary>
        /// Velocidade base × Speed do herói (Fluxo de Movimento, +1%/pt, teto +30% em SpeedStatRules).
        /// Também é a referência de normalização do blend de locomoção, então o gait (andar/correr) não muda
        /// de faixa: só a velocidade real sobe e o playback do clip acompanha a passada (TryGetStrideMatchedPlayback).
        /// </summary>
        /// <summary>Velocidade atual do herói no plano XZ no último tick de movimento.</summary>
        public Vector3 LastHeroVelocity { get; private set; }
        /// <summary>True enquanto o herói segue um destino de clique-para-mover no mapa.</summary>
        public bool HasActiveClickMove => _clickPath != null && _clickPath.Count > 0;

        public float EffectiveHeroMoveSpeed => HeroMoveSpeed * (Session != null ? Session.HeroMovementSpeedMultiplier : 1f);

        [Header("Referências do Clímax (Cenário B / C)")]
        public GameObject HiddenPortalStrongLight;
        public CutsceneVideoOverlayController CutsceneVideoOverlay;
        public CenarioCSlowMoDilemmaOverlay SlowMoDilemmaOverlay;
        public CavernCollapseFallingRocksController CavernCollapseRocks;

        private float _targetYawDegrees = -35f;
        private float _currentYawDegrees = -35f;
        // Órbita livre (t532u): o pitch também gira com o arrasto, suavizado, dentro de CameraOrbitRules.Min/MaxPitch.
        private float _targetPitchDegrees = float.NaN;
        private float _currentPitchDegrees = float.NaN;
        // Distância suavizada da colisão (NaN = ainda não amostrada) e elevação inteligente do ângulo de pitch ao trombar em objetos.
        private float _collisionDistance = float.NaN;
        private float _smartPitchLiftDeg;
        private float _smartYawOffsetDeg;
        private readonly SmartCameraOccluderFader _smartOccluderFader = new SmartCameraOccluderFader();
        private readonly Transform[] _cameraCollisionIgnore = new Transform[3];
        private Transform _heroActor;
        private HeroAnimationController _heroAnim;
        private CharacterWeaponAttachmentController _heroWeapon;
        private float _heroFootOffsetY;
        private float _currentHeroGroundY;
        private float _heroJumpOffsetY;
        private float _heroJumpVelocityY;
        private const float HeroJumpVelocity = 7.6f;
        private const float HeroJumpGravity = 22.0f;
        private Transform _partnerActor;
        private HeroAnimationController _partnerAnim;
        private CharacterWeaponAttachmentController _partnerWeapon;
        private float _partnerFootOffsetY;
        // Protagonista oficial (Kael/Aelira) quando o slot de parceiro já é do Valerius: segue o herói sem IA de combate de mundo
        private Transform _extraAllyActor;
        private HeroAnimationController _extraAllyAnim;
        private float _extraAllyFootOffsetY;
        private float _extraAllyVy;
        // Corpos de mundo por unidade da party (card da IA do Grupo): quem está em cada corpo após trocas de líder.
        private readonly Dictionary<Transform, CombatUnitState> _partyBodyUnits = new Dictionary<Transform, CombatUnitState>();
        // Identidade imutável (UnitId) presa a cada corpo físico 3D: impede que reconstruções do mapa ou TAB troquem Orion ↔ Kael ↔ Valerius.
        private readonly Dictionary<Transform, string> _partyBodyUnitIds = new Dictionary<Transform, string>();
        private string _failedExtraSpawnUnitId;
        private Transform _partyBodyHeroSeen, _partyBodyPartnerSeen, _partyBodyExtraSeen;
        private float _fallbackPartnerVy;
        private PetCompanionController _petController;
        public PetCompanionController PetController => _petController;
        private readonly List<HeroAnimationController> _ambientHumanoidAnimators = new List<HeroAnimationController>();
        private KharDunCenarioAGridData _gridA;
        private KharDunCenarioBGridData _gridB;
        private KharDunCenarioCGridData _gridC;

        private KoorDwarfShopPanel _dwarfShopPanel;
        private SaveSlotsModalPanel _saveSlotsPanel;
        private CheckpointBannerUI _checkpointBanner;
        // Compartilhado entre as cenas A -> B -> C (a GameSession é a mesma): o aviso do disco toca só na 1ª ativação de cada um
        private static readonly CheckpointFeedbackTracker CheckpointFeedback = new CheckpointFeedbackTracker();
        private readonly HashSet<string> _autoSavedCheckpointsInRange = new HashSet<string>(StringComparer.Ordinal);
        public const float CheckpointAutoTriggerRadiusMeters = 4.2f;
        public const float CheckpointRearmRadiusMeters = 6.8f;
        private TreasureChestWorldController _sceneChestController;
        private TreasureChestLootModalPanel _chestLootModal;
        private GameplayTutorialOverlay _tutorial;
        private bool _tutorialReviewHooked;
        private Text _objectiveText;
        private Text _promptText;
        private Transform _hudCanvasRoot;
        private readonly WorldInteractPromptView _worldPrompt = new WorldInteractPromptView();
        public static bool IsAnyToastVisible { get; private set; }
        private Text _toastText;
        private GameObject _toastRootGo;
        private Image _toastBg;
        private CanvasGroup _toastCanvasGroup;
        private float _toastFade;
        private float _toastTimer;
        private bool _dwarfEvacuationDialogueRunning;
        private Transform _cenarioCDwarfActor;
        private bool _bossEntryTriggered;
        private readonly CenarioCBossArenaLockdown _arenaLockdown = new CenarioCBossArenaLockdown();
        private CenarioCBossArenaBarrierView _arenaBarrier;
        public KharDunCenarioBGridData GridB => _gridB;
        public KharDunCenarioCGridData GridC => _gridC;
        public CenarioCBossArenaLockdown ArenaLockdown => _arenaLockdown;

        private GameObject _nearestInteractable;
        private string _nearestInteractableName = "";
        private GameObject _crystalBridgeObject;
        private readonly List<GameObject> _crystalBridgeLights = new List<GameObject>(3);
        private bool _crystalBridgeLightsCached;
        private bool _lastCrystalBridgeMaterialized;

        // Party (feat/party-join): encontro → diálogo → modal → seguir, Controle da IA e HUD do parceiro
        private PartyCompanionDirector _party;
        public PartyCompanionDirector Party => _party;

        // Combate em tempo real no mapa + malha de navegação só de dados (grid 1 = anda / 0 = bloqueado, degrau ≤ 1)
        private WalkGridNavGraph _nav;
        private KharDunWorldCombatController _worldCombat;
        private KharDunPillarPuzzleController _pillarPuzzle; // Cenário B: modal dos 4 símbolos + brilho + guerra
        public KharDunPillarPuzzleController PillarPuzzle => _pillarPuzzle;
        private readonly List<NavPoint> _clickPath = new List<NavPoint>();
        private int _clickPathIdx;
        private Vector3 _clickGoal;
        private float _clickStopDist;
        private string _lastSafeSocketName;
        private float _clickStuckTimer;
        private ValeriusMeditationHill.Result _meditationHill;
        private LeapOfFaithController _leapOfFaith;
        public Transform LeapOfFaithPerchTransform => _leapOfFaith != null && _leapOfFaith.Perch != null ? _leapOfFaith.Perch.transform : null;
        private ValeriusKnightIntroDirector _knightIntro;
        /// <summary>Diretor do 1º encontro com Valerius (fade, vídeo, ele em pé ao lado do herói, câmera de diálogo).</summary>
        public ValeriusKnightIntroDirector KnightIntro => _knightIntro;

        private SpeechBalloonDialogueOverlay _balloonDialogue;
        private StoryCutsceneOutcome _lastValeriusVideoOutcome = StoryCutsceneOutcome.MissingFile;
        private readonly List<KharDunWorldCombatController.SfxEnemyView> _bgmEnemyViews = new List<KharDunWorldCombatController.SfxEnemyView>(16);
        private float _bgmUpdateTimer;
        private float _combatBgmHoldTimer;

        /// <summary>
        /// Pedido de entrada de Valerius Korr na party (DS-28 / feat/party-join): dispara no fim da cena dele
        /// (vídeo terminado/pulado/ausente → diálogo em balões terminado/pulado). Se ninguém escutar, recruta direto
        /// com o aviso padrão. Quem escuta deve abrir o modal sem repetir o diálogo (já foi mostrado aqui).
        /// </summary>
        public static event Action<KharDunSceneRuntimeController> ValeriusPartyJoinRequested;

        /// <summary>
        /// Cena completa de Valerius (vídeo + diálogo) terminou: (controller, resultado do vídeo, diálogo pulado?).
        /// Dispara no mesmo frame, logo antes de <see cref="ValeriusPartyJoinRequested"/>.
        /// </summary>
        public static event Action<KharDunSceneRuntimeController, StoryCutsceneOutcome, bool> ValeriusEncounterSceneCompleted;

        /// <summary>Fim só do vídeo de introdução de Valerius (Played/Skipped/MissingFile/PlaybackError).</summary>
        public event Action<StoryCutsceneOutcome> ValeriusIntroCompleted;

        public SpeechBalloonDialogueOverlay BalloonDialogue => _balloonDialogue;

        public ValeriusMeditationHill.Result MeditationHill => _meditationHill;

        public WalkGridNavGraph NavGraph => _nav;
        public KharDunWorldCombatController WorldCombat => _worldCombat;
        public HeroAnimationController PartnerAnimator => _partnerAnim;
        public CharacterWeaponAttachmentController HeroWeapon => _heroWeapon;
        public CharacterWeaponAttachmentController PartnerWeapon => _partnerWeapon;
        public bool IsClickMoving => _clickPathIdx < _clickPath.Count;
        /// <summary>Atordoamento/derrota: bloqueia movimento e ações do herói por N segundos.</summary>
        public float HeroInputLockSeconds { get; set; }

        public GameSession Session { get; private set; }
        public Transform HeroTransform => _heroActor;
        public HeroAnimationController HeroAnimator => _heroAnim;
        public Transform PartnerTransform => _partnerActor;

        /// <summary>3º membro da party (acompanhante extra). Depois de trocas de líder pode ser qualquer herói que não seja o líder nem o squad[1].</summary>
        public Transform ExtraAllyTransform => _extraAllyActor;
        public HeroAnimationController ExtraAllyAnimator => _extraAllyAnim;
        public float ExtraAllyFootOffsetY => _extraAllyFootOffsetY;
        public CharacterWeaponAttachmentController ExtraAllyWeapon =>
            _extraAllyActor != null
                ? (_extraAllyWeapon != null && (_extraAllyWeapon.transform == _extraAllyActor || _extraAllyWeapon.transform.IsChildOf(_extraAllyActor))
                    ? _extraAllyWeapon
                    : (_extraAllyWeapon = _extraAllyActor.GetComponent<CharacterWeaponAttachmentController>()))
                : null;
        private CharacterWeaponAttachmentController _extraAllyWeapon;

        /// <summary>Unidade da party que ocupa o corpo do acompanhante extra (null se não houver).</summary>
        public CombatUnitState ExtraAllyUnit
        {
            get
            {
                if (_extraAllyActor == null || Session?.PlayerSquad == null) return null;
                EnsurePartyBodyUnits();
                if (!_partyBodyUnits.TryGetValue(_extraAllyActor, out var u) || u == null) return null;
                for (int k = 0; k < Session.PlayerSquad.Count; k++)
                {
                    if (IsSameUnit(Session.PlayerSquad[k], u)) return Session.PlayerSquad[k];
                }
                return null;
            }
        }

        /// <summary>
        /// Passo do acompanhante extra em direção a <paramref name="goal"/> (combate). Mesmas regras de piso/obstáculo do seguir.
        /// Devolve a distância horizontal restante até o objetivo.
        /// </summary>
        public float StepExtraAllyToward(Vector3 goal, float stopDistance, float dt)
        {
            var actor = _extraAllyActor;
            if (actor == null || _heroActor == null || dt <= 0f) return 0f;
            Vector3 pp = actor.position;
            Vector3 flat = new Vector3(goal.x - pp.x, 0f, goal.z - pp.z);
            float dist = flat.magnitude;
            float curFeetY = pp.y - _extraAllyFootOffsetY;
            Vector3 vel = Vector3.zero;
            Vector3 next = pp;
            if (dist > stopDistance && dist > 0.001f)
            {
                float speed = 4.2f * (Session != null ? Session.HeroMovementSpeedMultiplier : 1f);
                float stepLen = Mathf.Min(dist - stopDistance, speed * dt);
                Vector3 baseDir = flat / dist;
                Vector3 step = baseDir * stepLen;
                Vector3 cand = SlideActorAroundSolidBodies(actor, pp, pp + step);
                bool stepped = CanActorStep(actor, pp, cand, out float gy) && CombatLineOfSightAndDetour.HasClearBodyStep(pp, cand, actor);
                if (!stepped)
                {
                    float[] angles = { 35f, -35f, 70f, -70f, 105f, -105f, 135f, -135f };
                    for (int ai = 0; ai < angles.Length; ai++)
                    {
                        Vector3 altDir = Quaternion.Euler(0f, angles[ai], 0f) * baseDir;
                        Vector3 altCand = SlideActorAroundSolidBodies(actor, pp, pp + altDir * stepLen);
                        if (CanActorStep(actor, pp, altCand, out gy) && CombatLineOfSightAndDetour.HasClearBodyStep(pp, altCand, actor))
                        {
                            step = altCand - pp;
                            cand = altCand;
                            stepped = true;
                            break;
                        }
                    }
                }
                if (stepped)
                {
                    float g = HeroRuntimeSpawnAndLocomotion.SampleGroundY(cand, gy, actor, _heroActor);
                    next = new Vector3(cand.x, g + _extraAllyFootOffsetY, cand.z);
                    vel = (cand - pp) / dt;
                }
                Vector3 faceDir = vel.sqrMagnitude > 0.01f ? new Vector3(vel.x, 0f, vel.z).normalized : baseDir;
                actor.rotation = Quaternion.Slerp(actor.rotation, Quaternion.LookRotation(faceDir, Vector3.up), Mathf.Clamp01(dt * 10f));
            }
            else
            {
                float gy = IsWorldPointWalkable(pp, out float fg) ? fg : curFeetY;
                next = new Vector3(pp.x, HeroRuntimeSpawnAndLocomotion.SampleGroundY(pp, gy, actor, _heroActor) + _extraAllyFootOffsetY, pp.z);
                if (dist > 0.001f)
                    actor.rotation = Quaternion.Slerp(actor.rotation, Quaternion.LookRotation(flat / dist, Vector3.up), Mathf.Clamp01(dt * 10f));
            }
            if ((next - pp).sqrMagnitude > 1e-8f) actor.position = next;
            if (_extraAllyAnim != null && !_extraAllyAnim.IsTimedActionActive)
                HeroRuntimeSpawnAndLocomotion.DriveExplorationAnimation(_extraAllyAnim, vel, next.y - _extraAllyFootOffsetY, dt, false, SceneMoveSpeedForExtra());
            return Mathf.Max(0f, dist - (new Vector3(next.x - pp.x, 0f, next.z - pp.z)).magnitude);
        }

        private float SceneMoveSpeedForExtra() => HeroMoveSpeed;
        public float CurrentHeroGroundY => _currentHeroGroundY;
        public float CurrentHeroGroundDelta => _heroActor != null
            ? HeroRuntimeSpawnAndLocomotion.ComputeGroundFootDelta(_heroActor, _currentHeroGroundY)
            : 0f;
        public bool IsHiddenPortalActive =>
            Session != null && Session.Chapter01Trilogy != null && Session.Chapter01Trilogy.CenarioBHiddenPortalActive;

        /// <summary>
        /// Garante que monstros ativados por emboscada/pilares no Cenário B nasçam apenas no anel externo alcançável,
        /// NUNCA no precipício, na ponte inativa ou dentro da ilha central isolada sem acesso.
        /// </summary>
        public bool IsTileSafeForAmbushSpawn(int gx, int gy)
        {
            if (_gridB != null)
            {
                if (gx < 0 || gy < 0 || gx >= KharDunCenarioBGridData.Width || gy >= KharDunCenarioBGridData.Height)
                    return false;
                var kind = _gridB.Kinds[gx, gy];
                return kind != KharDunCenarioBTileKind.AbyssPrecipice
                    && kind != KharDunCenarioBTileKind.CrystalBridge
                    && kind != KharDunCenarioBTileKind.CentralIsland
                    && kind != KharDunCenarioBTileKind.CavernWall;
            }
            return _nav == null || _nav.IsWalkable(gx, gy);
        }

        public Vector3 ResolveHeroAnchorForSpawn(Vector3 fallback)
        {
            if (_heroActor != null) return _heroActor.position;
            Vector3 def = ResolveDefaultSpawnPoint();
            return def != Vector3.zero ? def : fallback;
        }

        public void BindSession(GameSession session)
        {
            Session = session;
            SharedPhase1Session = session;
        }

        private void Start()
        {
            HeroMoveSpeed = TerraNovaLocomotionRules.UnifiedHeroMoveSpeedMetersPerSec; // DS-215: mesma velocidade em todos os mapas
            if (ShouldSkipInitForDiscardedPreload()) return; // cena pré-carregada errada, descartada sob o loading
            if (Application.isPlaying && SliceInitUnderLoading)
            {
                // sob a tela de loading: uma etapa por frame (o vídeo continua rodando); o fade espera o portão
                Loading.LoadingSceneReadyGate.Hold(this);
                StartCoroutine(InitializeRuntimeSlicedAndRelease());
                return;
            }
            InitializeRuntime(session: null, createHudAndModals: true);
        }

        /// <summary>
        /// Inicialização completa da cena de Khar-Dûn (chamada por Start() no runtime e reutilizável em batch QA).
        /// </summary>
        public void InitializeRuntime(GameSession session = null, bool createHudAndModals = true)
        {
            var it = InitializeRuntimeCore(session, createHudAndModals, sliced: false);
            try { while (it.MoveNext()) { } }
            finally { _runtimeReady = true; }
        }

        /// <summary>Tempos (ms) das etapas da última inicialização (grid/nav, atores, HUD, ...), para medir a ativação.</summary>
        public static string LastInitTimings { get; private set; } = "";
        private readonly System.Text.StringBuilder _initTl = new System.Text.StringBuilder();
        private readonly System.Diagnostics.Stopwatch _initSw = new System.Diagnostics.Stopwatch();
        private bool _runtimeReady;
        private void InitStep(string k) { _initTl.Append(k).Append('=').Append(_initSw.Elapsed.TotalMilliseconds.ToString("0")).Append(' '); _initSw.Restart(); Loading.FrameTag.Init = "após " + k; }
        /// <summary>Frames mais pesados da inicialização fatiada (ms, com o passo em que caíram) — t564u.</summary>
        public static string LastInitWorstFrames { get; private set; } = "";

        /// <summary>
        /// Mesma inicialização de <see cref="InitializeRuntime"/>, uma etapa por frame, segurando a tela de loading
        /// (<see cref="Loading.LoadingSceneReadyGate"/>) — tira do Start() da ativação a montagem pesada (t563u).
        /// </summary>
        private IEnumerator InitializeRuntimeSlicedAndRelease()
        {
            try
            {
                var it = InitializeRuntimeCore(null, true, sliced: true);
                var worst = new List<KeyValuePair<double, string>>();
                var fsw = new System.Diagnostics.Stopwatch();
                while (true)
                {
                    string before = Loading.FrameTag.Init;
                    fsw.Restart();
                    bool more = it.MoveNext();
                    double fms = fsw.Elapsed.TotalMilliseconds;
                    worst.Add(new KeyValuePair<double, string>(fms, before + " → " + Loading.FrameTag.Init));
                    if (!more) break;
                    yield return it.Current;
                }
                worst.Sort((a, b) => b.Key.CompareTo(a.Key));
                var wsb = new System.Text.StringBuilder();
                for (int wi = 0; wi < worst.Count && wi < 6; wi++) wsb.Append(worst[wi].Key.ToString("0.0")).Append("ms[").Append(worst[wi].Value).Append("] ");
                LastInitWorstFrames = $"frames={worst.Count} " + wsb.ToString().Trim();
                Loading.FrameTag.Init = "";
            }
            finally { _runtimeReady = true; Loading.LoadingSceneReadyGate.Release(this, "[KharDunInit] " + LastInitTimings); }
            Debug.Log("[KharDunInit] " + LastInitTimings);
        }

        private IEnumerator InitializeRuntimeCore(GameSession session, bool createHudAndModals, bool sliced)
        {
            _initTl.Clear(); _initSw.Restart();
            // Garante relógio normal de gameplay ao entrar em qualquer cena de exploração (evita herdar slow-mo/pausa)
            Time.timeScale = 1f;

            if (TacticalCamera == null)
                TacticalCamera = Camera.main;

            if (session != null)
            {
                Session = session;
                SharedPhase1Session = session;
            }
            else if (Session == null)
            {
                if (SharedPhase1Session == null) SharedPhase1Session = new GameSession();
                Session = SharedPhase1Session;
            }

            // Garante que todos os Checkpoints & 4 Slots de Save da Fase 1 gravem no BD exclusivo do login autenticado!
            if (!string.IsNullOrEmpty(LocalAccountDatabaseService.ActiveUserSaveDirectory))
            {
                Session.ConfigureSaveRepository(new LocalJsonSaveRepository(LocalAccountDatabaseService.ActiveUserSaveDirectory));
            }
            if (LocalAccountDatabaseService.ActiveLoggedInAccount != null)
                Session.ActiveAccountId = LocalAccountDatabaseService.ActiveLoggedInAccount.AccountId;
            if (Session.Chapter01Trilogy != null
                && !Session.Chapter01Trilogy.Phase1Completed
                && !(Session.Journey != null && Session.Journey.Chapter01Completed))
            {
                Session.Chapter01Trilogy.ActiveMap = SceneKind == KharDunSceneKind.CenarioB_CavernaDos4Pilares
                    ? Chapter01MapId.Map2_KharDunCavern
                    : (SceneKind == KharDunSceneKind.CenarioC_CidadeDoKoorEColosso
                        ? Chapter01MapId.Map3_KharDunCenarioC
                        : Chapter01MapId.Map1_KharDunSurface);
            }
            Session.SynchronizeChronologicalStoryProgress();
            Session.LiveWorldPoseSync = SyncLiveHeroPoseToSession;
            Session.SyncStoryPartySquadForChapter01();
            PlanetDiscover.Presentation.Input.GameInputBindings.LoadForAccount(Session.ActiveAccountId);
            { InitStep("session"); if (sliced) { yield return null; _initSw.Restart(); } }

            if (SceneKind == KharDunSceneKind.CenarioA_CrateraDaNave)
            {
                _gridA = KharDunCenarioAGridData.Build();
                MinEnemyLevel = KharDunCenarioAGridData.CenarioAMinEnemyLevel;
                MaxEnemyLevel = KharDunCenarioAGridData.CenarioAMaxEnemyLevel;
            }
            else if (SceneKind == KharDunSceneKind.CenarioB_CavernaDos4Pilares)
            {
                // Ao voltar do Cenário C rumo à Nave Acidentada, garante a Ponte de Cristal sempre ativa para cruzar de volta!
                if (IsPendingReturnToCrashedShip && Session?.Chapter01Trilogy != null)
                {
                    Session.Chapter01Trilogy.CenarioBCrystalBridgeMaterialized = true;
                    Session.Chapter01Trilogy.CenarioBFloatingCrystalCollected = true;
                    Session.Chapter01Trilogy.CenarioBHiddenPortalActive = true;
                }
                _gridB = KharDunCenarioBGridData.Build();
                MinEnemyLevel = KharDunCenarioBGridData.MinEnemyLevel;
                MaxEnemyLevel = KharDunCenarioBGridData.MaxEnemyLevel;
            }
            else
            {
                _gridC = KharDunCenarioCGridData.Build();
                MinEnemyLevel = KharDunCenarioCGridData.MinEnemyLevel;
                MaxEnemyLevel = KharDunCenarioCGridData.BossEnemyLevel;
            }
            BuildNavGraph();
            if (_gridC != null)
            {
                KharDunCenarioCExpansionBuilder.EnsureInScene(this, _gridC);
                _arenaBarrier = CenarioCBossArenaBarrierView.Ensure(transform, _nav);
                bool inside = false;
                if (HeroTransform != null && KharDunCenarioCGridData.TryWorldToCell(HeroTransform.position.x, HeroTransform.position.z, out int hx, out int hy))
                    inside = _gridC.IsBossFightCell(hx, hy);
                bool defeated = IsColossoAlreadyDefeated;
                _arenaLockdown.Reconcile(inside, defeated);
                _arenaBarrier.SetSolid(_arenaLockdown.BarrierActive, instant: true);
            }
            { InitStep("grid+nav"); if (sliced) { yield return null; _initSw.Restart(); } }

            // Morro da Meditação de Valerius Korr (antes do herói: o chão da escada/platô precisa existir no spawn/snap)
            if (SceneKind == KharDunSceneKind.CenarioA_CrateraDaNave)
            {
                _meditationHill = ValeriusMeditationHill.Ensure();
                if (_meditationHill != null && _meditationHill.Root != null)
                {
                    _leapOfFaith = gameObject.GetComponent<LeapOfFaithController>() ?? gameObject.AddComponent<LeapOfFaithController>();
                    _leapOfFaith.EnsureBuiltOnHill(_meditationHill.Root.transform, pos =>
                    {
                        float fallbackY = IsWorldPointWalkable(pos, out float gy) ? gy : PlanetDiscover.Core.Navigation.LeapOfFaithRules.DefaultLandingY;
                        return HeroRuntimeSpawnAndLocomotion.SampleGroundY(pos, fallbackY, _heroActor, _partnerActor);
                    });
                }
                // 1º encontro (vídeo → em pé ao lado do herói → falas): ajoelhado só antes do vídeo
                _knightIntro = ValeriusKnightIntroDirector.Ensure(this);
                _knightIntro.ApplyProgressPose(Session?.Chapter01Trilogy);
                // Fase 2 (Cenário e História): Decals URP, 350–500 props em clusters (stalagmite_a só na caverna) e 4 vinhetas + VFX
                KharDunZoneAPhase2StoryDresser.EnsureInScene(transform, _gridA);
                // Garante que a Nave ANU acidentada em cena fique alinhada/assentada no solo, com texturas PBR 2K,
                // e remove fogueiras (ZA_Fogo_Nave_*) e cristais deslocados próximos à nave.
                AlignCrashedShipAndClearNearbyFiresAndCrystals();
                // Constrói terreno esculpido + biomas + colliders 1:1 ANTES do spawn do herói, skyline, navblocks e câmera inicial.
                PlanetDiscover.Presentation.Environment.KharDunPhase1BiomeEnvironmentBuilder.EnsureBuiltForCurrentScene(_gridA);
                // Substitui caixas inteiras de falésias com beiral pelos recortes da base real antes de RefreshPropNavigationBlocks().
                PlanetDiscover.Presentation.Environment.OverhangingCliffColliderSanitizer.SanitizeForCenarioA();
            }

            // Cristais decorativos: aplica textura PBR real (albedo + normal) e encosta os cristais dos pilares nos cantos da caverna.
            NormalizeCrystalClusterPropsOnScene();
            { InitStep("crystals"); if (sliced) { yield return null; _initSw.Restart(); } }

            // Props 3D (FBX sem collider de importação): precisa existir antes do spawn do herói.
            SolidWorldPropColliders.EnsureOnActiveScene();
            var zoneVeg = FindFirstObjectByType<KharDunZoneAVegetation>();
            if (zoneVeg != null) zoneVeg.EnsureSolidRockColliders();
            { InitStep("colliders"); if (sliced) { yield return null; _initSw.Restart(); } }
            RefreshPropNavigationBlocks();
            { InitStep("navblocks"); if (sliced) { yield return null; _initSw.Restart(); } }
            FindSceneActors();
            { InitStep("actors"); if (sliced) { yield return null; _initSw.Restart(); } }
            HD2DEnvironmentController.HarmonizeActiveSceneVolumes(IsDarkCavernScene);
            { InitStep("volumes"); if (sliced) { yield return null; _initSw.Restart(); } }
            EnsureDarkCavernRuntimeAtmosphere();
            PlanetDiscover.Presentation.Environment.BiomeVisualPolishUtility.SetKharDunCavernBFloorFill(SceneKind == KharDunSceneKind.CenarioB_CavernaDos4Pilares);
            if (SceneKind == KharDunSceneKind.CenarioB_CavernaDos4Pilares)
                PlanetDiscover.Presentation.Environment.BiomeVisualPolishUtility.LiftKharDunCavernBPost();
            KharDunCavernEnclosureController.EnsureInScene(this);
            // Saneador de texturas: depois de todos os construtores (expansão 5×, paredões, água, props e cristais).
            if (SceneKind == KharDunSceneKind.CenarioC_CidadeDoKoorEColosso || SceneKind == KharDunSceneKind.CenarioB_CavernaDos4Pilares)
                PlanetDiscover.Presentation.Environment.KharDunMissingTextureSanitizer.RunOnce();
            // Fase 1 AAA: luz/cor limpa + horizonte aberto em camadas (troca o paredão da cratera).
            KharDunPhase1Skyline.EnsureInScene(this);
            {
                var zoneAtmoWeather = FindFirstObjectByType<KharDunZoneAtmosphere>();
                RealisticWaterInteractionController waterCtrl = null;
                var weatherPreset = IsDarkCavernScene
                    ? PlanetDiscover.Core.World.ScenarioWeatherPreset.KharDunCavern
                    : PlanetDiscover.Core.World.ScenarioWeatherPreset.KharDunSurface;
                PlanetDiscover.Presentation.Environment.DynamicCloudAndRainController.EnsureFor(
                    this,
                    weatherPreset,
                    anchorGetter: () => _heroActor != null ? _heroActor.position : CameraFocusPoint,
                    sunLightGetter: () =>
                    {
                        if (zoneAtmoWeather != null && zoneAtmoWeather.Sun != null) return zoneAtmoWeather.Sun;
                        if (_cachedEnvController != null && _cachedEnvController.SunLight != null) return _cachedEnvController.SunLight;
                        return RenderSettings.sun;
                    },
                    outdoorSkyActiveGetter: () => !IsDarkCavernScene,
                    standingInWaterGetter: () =>
                    {
                        if (waterCtrl == null) waterCtrl = FindFirstObjectByType<RealisticWaterInteractionController>();
                        return waterCtrl != null && waterCtrl.IsHeroInWater;
                    },
                    cloudAltitudeAboveGround: 40f);
            }
            { InitStep("atmosphere"); if (sliced) { yield return null; _initSw.Restart(); } }
            EnsureCaveEntranceNeonGlow();
            EnsureOpenFrontierExtension();
            // Re-bake final: atores, enclosure (B/C), remocao das pedras legadas de borda e frontier ja finalizaram.
            RefreshPropNavigationBlocks();
            // Cristais e fogos iluminam de verdade (monstros e herói em volta), pisos do KharDunLightingProfile.
            KharDunSourceLightRig.Apply(IsDarkCavernScene);
            { InitStep("neon"); if (sliced) { yield return null; _initSw.Restart(); } }
            if (createHudAndModals)
            {
                if (sliced) { var hudE = EnsureHudAndModalsCore(true); while (hudE.MoveNext()) yield return hudE.Current; }
                else EnsureHudAndModals();
                { InitStep("hud"); if (sliced) { yield return null; _initSw.Restart(); } }
                if (sliced) { var chE = EnsureSceneChestsAndLootModalCore(true); while (chE.MoveNext()) yield return chE.Current; }
                else EnsureSceneChestsAndLootModal();
                { InitStep("chests"); if (sliced) { yield return null; _initSw.Restart(); } }
                if (sliced) { var gu = GameplayUiRuntime.EnsureSliced(gameObject, Session, null); while (gu.MoveNext()) { yield return gu.Current; _initSw.Restart(); } }
                else GameplayUiRuntime.Ensure(gameObject, Session);
                { InitStep("gameplayUi"); if (sliced) { yield return null; _initSw.Restart(); } }
                var menu = FindFirstObjectByType<HudShortcutsMenu>();
                menu?.SetHostFactory(BuildShortcutHost);
                EnsureGameplayTutorial();
                { InitStep("tutorial"); if (sliced) { yield return null; _initSw.Restart(); } }
            }
            BindOpenFrontierMinimapSource();
            SyncSceneVisualsWithProgress();
            { InitStep("visuals"); if (sliced) { yield return null; _initSw.Restart(); } }
            ApplyCameraTransform(immediate: true);
            { InitStep("camera"); if (sliced) { yield return null; _initSw.Restart(); } }

            // Combate em tempo real no próprio mapa (Cenário B é puro puzzle: sem monstros, mas o componente fica inerte)
            _worldCombat = GetComponent<KharDunWorldCombatController>() ?? gameObject.AddComponent<KharDunWorldCombatController>();
            _worldCombat.Bind(this);
            EnsureHeroStandableAndGroundedAfterBind();
            ConfigureSafeAreaForScene(); // t673u: área segura da base (Cenário A)
            { InitStep("combat"); if (sliced) { yield return null; _initSw.Restart(); } }

            if (createHudAndModals)
            {
                // HUD já existente (ex.: criado antes): usa o canvas raiz do texto de objetivo
                if (_hudCanvasRoot == null && _objectiveText != null && _objectiveText.canvas != null)
                    _hudCanvasRoot = _objectiveText.canvas.rootCanvas.transform;
                if (sliced) { var pe = PartyCompanionDirector.EnsureSliced(this, _hudCanvasRoot, d => _party = d); while (pe.MoveNext()) { yield return pe.Current; _initSw.Restart(); } }
                else _party = PartyCompanionDirector.Ensure(this, _hudCanvasRoot);
            }
            // Sempre (com ou sem HUD): pet + parceiro ao lado após o spawn da cena / load.
            NotifyCompanionsHeroRelocated(CompanionRelocateReason.SceneInit);
            { InitStep("party"); if (sliced) { yield return null; _initSw.Restart(); } }
            if (SceneKind == KharDunSceneKind.CenarioB_CavernaDos4Pilares && Application.isPlaying)
                BindPillarPuzzle();
            { InitStep("pillars"); if (sliced) { yield return null; _initSw.Restart(); } }

            if (Application.isPlaying)
            {
                var bgm = GameAudioManager.EnsureGlobal();
                GameAudioManager.EnsureAudioListener(TacticalCamera);
                bgm?.SetBgmSuspended(false);
                bgm?.PlayBgm(ResolveDefaultExplorationBgmTrack(), immediate: false);
                if (bgm != null)
                {
                    var radio = BgmMusicPlayerOverlay.Ensure(bgm);
                    radio?.SetDiscreetModalMode(false);
                    radio?.SetExternalSuppressed(false);
                }
            }
            InitStep("audio");
            if (Application.isPlaying && Session != null)
            {
                SyncLiveHeroPoseToSession(Session);
                string kdScene = ResolveCurrentKharDunSceneName();
                string kdLabel = ResolveCurrentKharDunLocationLabel();
                var autoSaveRes = Session.TryAutoSaveOnFirstPlanetEntry("planet_khar_dun", kdLabel, kdScene, out _);
                if (autoSaveRes.Ok)
                    ShowToast(autoSaveRes.Message);
            }
            LastInitTimings = _initTl.ToString().Trim();
            _runtimeReady = true;
        }

        private string ResolveCurrentKharDunSceneName()
        {
            if (SceneKind == KharDunSceneKind.CenarioB_CavernaDos4Pilares) return SceneNameB;
            if (SceneKind == KharDunSceneKind.CenarioC_CidadeDoKoorEColosso) return SceneNameC;
            return SceneNameA;
        }

        private string ResolveCurrentKharDunLocationLabel()
        {
            if (SceneKind == KharDunSceneKind.CenarioB_CavernaDos4Pilares)
                return "Khar-Dûn · Caverna dos 4 Pilares";
            if (SceneKind == KharDunSceneKind.CenarioC_CidadeDoKoorEColosso)
                return "Khar-Dûn · Cidade do Koor";
            return "Khar-Dûn · Cratera da Nave";
        }

        private void SyncLiveHeroPoseToSession(GameSession targetSession)
        {
            if (targetSession == null) return;
            Vector3 pos = _heroActor != null ? _heroActor.position : CameraFocusPoint;
            float yaw = _heroActor != null ? _heroActor.eulerAngles.y : targetSession.HeroYawDegrees;
            string sceneName = UnityEngine.SceneManagement.SceneManager.GetActiveScene().name;
            if (string.IsNullOrWhiteSpace(sceneName)) sceneName = ResolveCurrentKharDunSceneName();
            targetSession.UpdateLiveHeroPose(pos.x, pos.z, yaw, sceneName);
        }

        private GameBgmTrack ResolveDefaultExplorationBgmTrack()
        {
            return SceneKind == KharDunSceneKind.CenarioA_CrateraDaNave
                ? GameBgmTrack.KharDunDesert
                : GameBgmTrack.DarkCavernAbyss;
        }

        private void UpdateSceneBgm(float unscaledDt)
        {
            if (!Application.isPlaying) return;
            if (_combatBgmHoldTimer > 0f)
                _combatBgmHoldTimer = Mathf.Max(0f, _combatBgmHoldTimer - unscaledDt);

            _bgmUpdateTimer -= unscaledDt;
            if (_bgmUpdateTimer > 0f) return;
            _bgmUpdateTimer = 0.25f;

            var audio = GameAudioManager.EnsureGlobal();
            if (audio == null) return;

            GameBgmTrack desired;
            if (_worldCombat != null && _worldCombat.SfxBossEngaged && _worldCombat.IsBossActive)
            {
                _combatBgmHoldTimer = 3.5f;
                desired = GameBgmTrack.BossBattle;
            }
            else
            {
                bool inCombat = false;
                if (_worldCombat != null)
                {
                    _worldCombat.SfxCollectEnemies(_bgmEnemyViews);
                    for (int i = 0; i < _bgmEnemyViews.Count; i++)
                    {
                        var st = _bgmEnemyViews[i].State;
                        if (st == KharDunWorldCombatController.SfxEnemyState.Chase ||
                            st == KharDunWorldCombatController.SfxEnemyState.Attack)
                        {
                            inCombat = true;
                            break;
                        }
                    }
                }

                if (inCombat)
                {
                    _combatBgmHoldTimer = 3.5f;
                    desired = GameBgmTrack.TacticalCombat;
                }
                else if (_combatBgmHoldTimer > 0f)
                {
                    desired = GameBgmTrack.TacticalCombat;
                }
                else
                {
                    desired = ResolveDefaultExplorationBgmTrack();
                }
            }

            audio.PlayBgm(desired);
        }

        /// <summary>Liga o Enigma dos 4 Pilares (modal + brilho + guerra). Público para o harness de captura em batchmode.</summary>
        public KharDunPillarPuzzleController BindPillarPuzzle()
        {
            if (_pillarPuzzle == null)
                _pillarPuzzle = GetComponent<KharDunPillarPuzzleController>() ?? gameObject.AddComponent<KharDunPillarPuzzleController>();
            _pillarPuzzle.Bind(this);
            return _pillarPuzzle;
        }

        /// <summary>Morte do herói: depois do rewind, os pilares resetam e os erros acumulados ficam (para o Valerius ajudar no 3º).</summary>
        public void NotifyPillarPuzzleAfterDeathRewind(int pillarAttemptsBeforeRewind)
        {
            if (_pillarPuzzle == null || Session?.Chapter01Trilogy == null) return;
            _pillarPuzzle.OnHeroDeathRewind(pillarAttemptsBeforeRewind);
            RefreshObjectiveText();
        }

        /// <summary>Enigma resolvido (pelo herói ou pelo Valerius): ponte aparece, objetivo atualiza.</summary>
        public void OnPillarPuzzleSolved()
        {
            var p = Session?.Chapter01Trilogy;
            if (p != null)
            {
                p.CenarioBPillarPuzzleSolved = true;
                p.CenarioBCrystalBridgeMaterialized = true;
                p.ReconcileChronologicalState(Session?.CenarioCBossDilemma, Session?.Journey?.Chapter01Completed == true);
            }
            if (Session?.MainStory != null && Session.MainStory.CurrentChapterIndex == 1)
                Session.MainStory.ChapterPuzzleSolved = true;
            Session?.SynchronizeChronologicalStoryProgress();
            Session?.SyncMainStoryChapterOnline();
            SyncSceneVisualsWithProgress();
            RefreshPropNavigationBlocks();
            Session?.NotifyStateChanged();
            ShowToast(p != null && p.CenarioBPillarSolvedByPartner
                ? "Valerius resolveu o enigma! Os pilares brilham em roxo e azul — a Ponte de Cristal se materializou."
                : "ENIGMA RESOLVIDO! Os pilares brilham em roxo e azul — a Ponte de Cristal se materializou sobre o Precipício!");
        }

        public void RefreshObjectiveText()
        {
            if (_objectiveText != null && Session?.Chapter01Trilogy != null)
                _objectiveText.text = Session.Chapter01Trilogy.ActiveObjectiveText;
            Session?.NotifyStateChanged();
        }

        /// <summary>
        /// Malha de navegação = matemática pura sobre o grid do cenário: Walkable (1/0) + ElevationSteps.
        /// Nada é pintado nem alterado na cena. Herói (clique/WASD), IA e Boss usam o mesmo grafo.
        /// </summary>
        /// <summary>Bloqueia no A* as células cujo centro está ocupado por um prop (cápsula do herói).</summary>
        public void RefreshPropNavigationBlocks()
        {
            if (_nav == null) return;
            WalkGridPropOccupancy.Refresh(_nav, (x, z) => SampleSculptedGroundYForNav(x, z), _heroActor, _partnerActor, _extraAllyActor);
            if (_arenaBarrier != null && _arenaLockdown != null && _arenaLockdown.BarrierActive)
                _arenaBarrier.SetSolid(true, instant: true);
        }

        private float SampleSculptedGroundYForNav(float x, float z)
        {
            if (_gridA != null)
                return PlanetDiscover.Presentation.Environment.KharDunPhase1BiomeEnvironmentBuilder.SampleUnifiedGroundY(_gridA, x, z);

            if (_gridB != null)
            {
                int gx = Mathf.Clamp(Mathf.FloorToInt(x / KharDunCenarioBGridData.TileSizeMeters), 0, KharDunCenarioBGridData.Width - 1);
                int gy = Mathf.Clamp((KharDunCenarioBGridData.Height - 1) - Mathf.FloorToInt(z / KharDunCenarioBGridData.TileSizeMeters), 0, KharDunCenarioBGridData.Height - 1);
                if (_gridB.Kinds[gx, gy] == KharDunCenarioBTileKind.CrystalBridge)
                    return _gridB.GetWorldYAt(gx, gy);

                bool nearAbyss = false;
                bool nearWall = false;
                for (int dx = -1; dx <= 1 && (!nearAbyss || !nearWall); dx++)
                for (int dy = -1; dy <= 1 && (!nearAbyss || !nearWall); dy++)
                {
                    if (dx == 0 && dy == 0) continue;
                    int nx = gx + dx;
                    int ny = gy + dy;
                    if (nx < 0 || nx >= KharDunCenarioBGridData.Width || ny < 0 || ny >= KharDunCenarioBGridData.Height)
                        continue;
                    var nk = _gridB.Kinds[nx, ny];
                    if (nk == KharDunCenarioBTileKind.AbyssPrecipice || nk == KharDunCenarioBTileKind.CrystalBridge)
                        nearAbyss = true;
                    else if (nk == KharDunCenarioBTileKind.CavernWall)
                        nearWall = true;
                }
                return KharDunTerrainSculptRules.SampleCavernBSculptedFloorY(
                    gx, gy, _gridB.ElevationSteps[gx, gy], KharDunCenarioBGridData.HeightStepMeters, x, z, nearAbyss, nearWall);
            }

            if (_gridC != null)
            {
                if (!KharDunCenarioCGridData.TryWorldToCell(x, z, out int gx, out int gy))
                    return 0f;
                if (KharDunCenarioCGridData.IsInsideLegacyBakedFloor(gx, gy))
                    return _gridC.GetWorldYAt(gx, gy);

                int elev = _gridC.ElevationSteps[gx, gy];
                bool nearWall = false;
                bool nearStep = false;
                for (int dx = -1; dx <= 1 && (!nearWall || !nearStep); dx++)
                for (int dy = -1; dy <= 1 && (!nearWall || !nearStep); dy++)
                {
                    if (dx == 0 && dy == 0) continue;
                    int nx = gx + dx;
                    int ny = gy + dy;
                    if (!_gridC.InBounds(nx, ny) || _gridC.Kinds[nx, ny] == KharDunCenarioCTileKind.CavernRock)
                        nearWall = true;
                    else if (_gridC.Walkable[nx, ny] && _gridC.ElevationSteps[nx, ny] != elev)
                        nearStep = true;
                }
                return KharDunTerrainSculptRules.SampleCavernCSculptedFloorY(
                    gx, gy, (byte)_gridC.Kinds[gx, gy], elev, KharDunCenarioCGridData.HeightStepMeters, x, z, nearWall, nearStep);
            }

            return 0f;
        }

        private void EnsureHeroStandableAndGroundedAfterBind()
        {
            if (_heroActor == null) return;
            float sampledY = HeroRuntimeSpawnAndLocomotion.SampleGroundY(
                CameraFocusPoint, _currentHeroGroundY, _heroActor, _partnerActor,
                ExplorationMaxStepUpMeters, _currentHeroGroundY);
            bool standable = IsWorldPointStandable(CameraFocusPoint, out _);
            if (!standable || Mathf.Abs(sampledY - _currentHeroGroundY) > 0.15f)
            {
                if (!standable)
                {
                    bool recovered =
                        HeroRuntimeSpawnAndLocomotion.SnapToNearestWalkable(CameraFocusPoint, IsWorldPointStandable, out Vector3 snapped, out float snapGridY, 9.6f)
                        || HeroRuntimeSpawnAndLocomotion.SnapToNearestWalkable(CameraFocusPoint, IsWorldPointStandable, out snapped, out snapGridY, 24.0f)
                        || HeroRuntimeSpawnAndLocomotion.SnapToNearestWalkable(CameraFocusPoint, IsWorldPointWalkable, out snapped, out snapGridY, 24.0f);
                    if (recovered)
                    {
                        float realY = HeroRuntimeSpawnAndLocomotion.SampleGroundY(
                            snapped, snapGridY, _heroActor, _partnerActor,
                            ExplorationMaxStepUpMeters, _currentHeroGroundY);
                        _currentHeroGroundY = realY;
                        CameraFocusPoint = new Vector3(snapped.x, realY, snapped.z);
                    }
                    else
                    {
                        _currentHeroGroundY = sampledY;
                        CameraFocusPoint = new Vector3(CameraFocusPoint.x, sampledY, CameraFocusPoint.z);
                    }
                }
                else
                {
                    _currentHeroGroundY = sampledY;
                    CameraFocusPoint = new Vector3(CameraFocusPoint.x, sampledY, CameraFocusPoint.z);
                }

                _heroActor.position = new Vector3(
                    CameraFocusPoint.x, _currentHeroGroundY + _heroJumpOffsetY + _heroFootOffsetY, CameraFocusPoint.z);
                ApplyCameraTransform(immediate: true);
            }
        }

        private void BuildNavGraph()
        {
            if (_gridA != null)
                _nav = new WalkGridNavGraph(KharDunCenarioAGridData.Width, KharDunCenarioAGridData.Height,
                    KharDunCenarioAGridData.TileSizeMeters, KharDunCenarioAGridData.HeightStepMeters,
                    (x, y) => _gridA.Walkable[x, y], (x, y) => _gridA.ElevationSteps[x, y]);
            else if (_gridB != null)
                _nav = new WalkGridNavGraph(KharDunCenarioBGridData.Width, KharDunCenarioBGridData.Height,
                    KharDunCenarioBGridData.TileSizeMeters, KharDunCenarioBGridData.HeightStepMeters,
                    (x, y) => _gridB.IsWalkable(x, y, Session?.Chapter01Trilogy != null && Session.Chapter01Trilogy.CenarioBCrystalBridgeMaterialized),
                    (x, y) => _gridB.ElevationSteps[x, y]);
            else if (_gridC != null)
                _nav = new WalkGridNavGraph(KharDunCenarioCGridData.Width, KharDunCenarioCGridData.Height,
                    KharDunCenarioCGridData.TileSizeMeters, KharDunCenarioCGridData.HeightStepMeters,
                    (x, y) => _gridC.Walkable[x, y], (x, y) => _gridC.ElevationSteps[x, y],
                    KharDunCenarioCGridData.WorldOriginX, KharDunCenarioCGridData.WorldOriginZ);
        }

        /// <summary>
        /// Re-instancia o protagonista ativo de acordo com `GameSettingsManager.HeroGender` no spawn padrão do mapa.
        /// </summary>
        public void RespawnHeroAtDefaultSpawn()
        {
            if (_heroActor != null)
            {
                _partyBodyUnits.Remove(_heroActor);
                _partyBodyUnitIds.Remove(_heroActor);
                _heroAnim?.DisposeGraphForBatch();
                var oldGo = _heroActor.gameObject;
                _heroActor = null;
                _heroAnim = null;
                _heroWeapon = null;
                if (Application.isPlaying) Destroy(oldGo);
                else DestroyImmediate(oldGo);
            }

            Vector3 defaultSpawn = ResolveDefaultSpawnPoint();
            var rig = HeroRuntimeSpawnAndLocomotion.SpawnOrReplaceRuntimeHero(
                existingPlaceholder: null,
                fallbackSpawnPos: defaultSpawn,
                fallbackYawDegrees: 90f,
                session: Session,
                parent: null,
                combatStance: false,
                equipWeapon: true);

            _heroActor = rig.Transform;
            ApplyCenarioAHeroRim(rig.Transform); // AAA Fase 1: contorno âmbar do entardecer (só visual)
            HeroRuntimeSpawnAndLocomotion.AuditAndHealActorRenderers(_heroActor, "KharDunHeroRespawn");
            _heroAnim = rig.AnimatorController;
            _heroWeapon = rig.WeaponController;
            _heroFootOffsetY = rig.FootOffsetY;
            _failedExtraSpawnUnitId = null;
            if (_heroActor != null && Session?.PlayerSquad != null && Session.PlayerSquad.Count > 0)
            {
                RegisterPartyBody(_heroActor, Session.PlayerSquad[0]);
                RememberPartyBodyActors();
            }

            HeroRuntimeSpawnAndLocomotion.SnapToNearestWalkable(defaultSpawn, IsWorldPointStandable, out Vector3 validSpawn, out float gridGroundY);
            float realGroundY = HeroRuntimeSpawnAndLocomotion.SampleGroundY(validSpawn, gridGroundY, _heroActor, _partnerActor);
            _currentHeroGroundY = realGroundY;
            CameraFocusPoint = new Vector3(validSpawn.x, realGroundY, validSpawn.z);
            if (_heroActor != null)
            {
                _heroActor.position = new Vector3(validSpawn.x, realGroundY + _heroFootOffsetY, validSpawn.z);
                PlanetDiscover.Presentation.UI.WorldOverheadVitalsAndTargetOverlay.RegisterLiveHero(_heroActor);
                BindHeroPotionAura();
            }
            AttachHeroMountRig();

            ApplyCameraTransform(immediate: true);
            NotifyCompanionsHeroRelocated(CompanionRelocateReason.Teleport);
            BindHeroPotionAura();
        }

        private void BindHeroPotionAura()
        {
            if (_heroActor == null) return;
            PotionLiquidAuraController.BindHero(_heroActor, () =>
                Session != null && Session.PlayerSquad != null && Session.PlayerSquad.Count > 0 ? Session.PlayerSquad[0] : null);
        }

        private bool IsHeroMountedOnFrontier =>
            SceneKind == KharDunSceneKind.CenarioA_CrateraDaNave
            && Session != null
            && Session.IsMounted
            && Session.ActiveMountSpeedMetersPerSec > 0.01f;

        private bool IsHeroFlyingOnFrontier =>
            IsHeroMountedOnFrontier
            && Session.ActiveMountMode == MountTravelMode.Flight;

        private void AttachHeroMountRig()
        {
            if (SceneKind == KharDunSceneKind.CenarioA_CrateraDaNave)
            {
                if (_heroActor != null)
                    HeroMountRigController.AttachOrGet(_heroActor.gameObject, Session, "Scene_KharDun_CenarioA");
                return;
            }

            if (Session != null && Session.IsMounted)
                Session.SetMounted(false, SceneKind == KharDunSceneKind.CenarioB_CavernaDos4Pilares ? SceneNameB : SceneNameC);
        }

        private void EnsurePetController()
        {
            if (_petController != null) return;
            _petController = gameObject.GetComponent<PetCompanionController>()
                ?? gameObject.AddComponent<PetCompanionController>();
            _petController.EnsureRoot(transform);
            _petController.WalkableConstraint = IsPetPointWalkableInKharDun;
        }

        private bool IsPetPointWalkableInKharDun(Vector3 flatPos)
        {
            if (!IsWorldPointWalkable(flatPos, out float gridY)) return false;
            float baseY = HeroRuntimeSpawnAndLocomotion.SampleGroundY(flatPos, gridY, _heroActor, _partnerActor);
            return !CharacterCollisionSweep.IsBlockedAt(
                flatPos,
                baseY,
                0.28f,
                1.05f,
                ExplorationMaxStepUpMeters,
                _heroActor,
                _partnerActor);
        }

        private float SamplePetGroundY(Vector3 worldPos)
        {
            float fallbackY = IsWorldPointWalkable(worldPos, out float gridY) ? gridY : _currentHeroGroundY;
            return HeroRuntimeSpawnAndLocomotion.SampleGroundY(worldPos, fallbackY, _heroActor, _partnerActor);
        }

        private void UpdatePetCompanion(float dt)
        {
            if (Session == null || _heroActor == null) return;
            EnsurePetController();
            bool isDarkCavern = SceneKind != KharDunSceneKind.CenarioA_CrateraDaNave;
            _petController.UpdateLiveForActor(Session, _heroActor, SamplePetGroundY, dt, visible: true, isNight: isDarkCavern);
        }

        private void EnsureSceneChestsAndLootModal()
        {
            var e = EnsureSceneChestsAndLootModalCore(false);
            while (e.MoveNext()) { }
        }

        private IEnumerator EnsureSceneChestsAndLootModalCore(bool sliced)
        {
            if (_sceneChestController == null)
            {
                _sceneChestController = gameObject.GetComponent<TreasureChestWorldController>()
                    ?? gameObject.AddComponent<TreasureChestWorldController>();
                _sceneChestController.EnsureRoot(transform);
            }
            { InitStep("chests.ctrl"); if (sliced) { yield return null; _initSw.Restart(); } }

            if (_chestLootModal == null)
            {
                var existingTheme = FindFirstObjectByType<UIThemeAndPanelManager>();
                if (existingTheme == null)
                {
                    existingTheme = gameObject.AddComponent<UIThemeAndPanelManager>();
                    existingTheme.EnsureInitialized();
                }
                { InitStep("chests.theme"); if (sliced) { yield return null; _initSw.Restart(); } }
                _chestLootModal = FindFirstObjectByType<TreasureChestLootModalPanel>();
                if (_chestLootModal == null)
                {
                    _chestLootModal = gameObject.AddComponent<TreasureChestLootModalPanel>();
                    _chestLootModal.Initialize(existingTheme);
                }
            }
            if (_chestLootModal != null)
            {
                _chestLootModal.SetActiveHeroUnitProvider(() =>
                    Session?.PlayerSquad != null && Session.PlayerSquad.Count > 0 ? Session.PlayerSquad[0] : null);
            }

            { InitStep("chests.modal"); if (sliced) { yield return null; _initSw.Restart(); } }
            // Conecta todos os Socket_Chest_* existentes da cena com Collider clicável + animação de balanço e brilho!
            var socketsRoot = GameObject.Find("06_Gameplay_Sockets_And_Triggers") ?? GameObject.Find("05_Gameplay_Sockets_And_Triggers");
            if (socketsRoot != null)
            {
                foreach (Transform child in socketsRoot.transform)
                {
                    if (!child.name.StartsWith("Socket_Chest_", StringComparison.OrdinalIgnoreCase)) continue;
                    if (_gridA != null)
                    {
                        float groundY = PlanetDiscover.Presentation.Environment.KharDunPhase1BiomeEnvironmentBuilder.SampleUnifiedGroundY(
                            _gridA, child.position.x, child.position.z);
                        if (Mathf.Abs(groundY - child.position.y) <= 0.8f)
                        {
                            Vector3 cp = child.position;
                            cp.y = groundY;
                            child.position = cp;
                        }
                    }
                    var existingCol = child.GetComponent<BoxCollider>();
                    if (existingCol == null)
                    {
                        existingCol = child.gameObject.AddComponent<BoxCollider>();
                        existingCol.center = new Vector3(0f, 0.6f, 0f);
                        existingCol.size = new Vector3(1.6f, 1.3f, 1.4f);
                    }
                    var visualPivot = child.Find("ChestVisualPivot");
                    if (visualPivot == null)
                    {
                        visualPivot = new GameObject("ChestVisualPivot").transform;
                        visualPivot.SetParent(child, false);
                        visualPivot.localPosition = Vector3.zero;
                        visualPivot.localRotation = Quaternion.identity;
                        visualPivot.localScale = Vector3.one;
                    }
                    var sceneClosed = TreasureChestModelFit.FindSceneClosedChestNear(child.position);
                    if (TryComputeChestApproachYaw(child.position, out float chestYaw))
                    {
                        TreasureChestFacingTransforms.Orient(child, sceneClosed, chestYaw);
                    }
                    var inter = child.GetComponent<TreasureChestInteractable3D>();
                    if (inter == null)
                    {
                        inter = child.gameObject.AddComponent<TreasureChestInteractable3D>();
                        var light = child.GetComponentInChildren<Light>();
                        if (light == null)
                        {
                            var lg = new GameObject("ChestGlowLight");
                            lg.transform.SetParent(child, false);
                            lg.transform.localPosition = new Vector3(0f, 1.3f, 0f);
                            light = lg.AddComponent<Light>();
                            light.type = LightType.Point;
                            light.shadows = LightShadows.None;
                        }
                        light.color = new Color(1.00f, 0.78f, 0.36f);
                        light.intensity = 2.6f;
                        light.range = 6.0f;
                        var envLight = light.GetComponent<KharDunEnvLight>();
                        if (envLight == null) envLight = light.gameObject.AddComponent<KharDunEnvLight>();
                        envLight.LightMode = KharDunEnvLight.Mode.Steady;
                        envLight.BaseIntensity = light.intensity;
                        envLight.BaseRange = light.range;
                        envLight.CullDistance = 40f;
                        envLight.Priority = 2f;
                        envLight.AllowShadows = false;
                        var chestLang = Session != null ? Session.ActiveLanguage : GameSettingsManager.CurrentLanguage;
                        inter.Configure(child.name, TreasureChestKind.Common, TreasureChestDisplayCatalog.FormatStaticChestTitle(child.name, chestLang), visualPivot, null, light, null);
                    }
                    if (sceneClosed != null && inter.ClosedModelRoot == null)
                    {
                        TreasureChestModelFit.AdoptSceneClosedModel(visualPivot, sceneClosed, inter.ChestKind);
                    }
                    TreasureChestWorldController.TryAttachOpenModel(inter);
                    bool alreadyOpened =
                        IsChapter01ChestOpened(child.name)
                        || (Session?.TreasureChests != null && Session.TreasureChests.IsOpened(inter.ChestId));
                    inter.SetOpenedVisual(alreadyOpened);
                    if (inter.GlowLight != null)
                    {
                        var chestEnvLight = inter.GlowLight.GetComponent<KharDunEnvLight>();
                        if (chestEnvLight != null)
                            chestEnvLight.enabled = !alreadyOpened;
                    }
                }
                RefreshPropNavigationBlocks(); // colisor do baú agora tem o tamanho real (fechado == aberto)
            }

            SyncDroppedSuperChestsNow(playSkyDrop: false);
            HideDefeatedEncounterVisuals();
            EnsureStartCheckpointSocket(); // t673u: checkpoint inicial perto do spawn (Cenário A)
            EnsureOfficialCheckpointVisualsOnScene();
            SyncCheckpointMonoliths(instant: true);
            // TRAVA: todo interagível desta cena precisa de visual 3D (editor/dev build gritam erro se faltar)
            InteractableVisualGuard.VerifyRuntimeScene(gameObject.scene, "início da cena " + SceneKind);
        }

        private static Material _cachedCrystalClusterCyanMat;
        private static Material _cachedCrystalClusterVioletMat;
        private static Material _cachedCrystalClusterAmberMat;
        private static Material _cachedCrystalGemCyanMat;
        private static Material _cachedCrystalGemVioletMat;
        private static Material _cachedCrystalGemAmberMat;
        private static Material _cachedCrystalLanternCyanMat;
        private static Material _cachedCrystalLanternAmberMat;
        private static Material _cachedCrystalLanternVioletMat;
        private static Material _cachedDestinyCrystalMat;
        private static Material _cachedCrystalPedestalBaseMat;

        /// <summary>Yaw que aponta a frente do baú para o corredor de chegada na grade andável desta cena.</summary>
        private bool TryComputeChestApproachYaw(Vector3 worldPos, out float yaw)
        {
            yaw = TreasureChestApproachFacing.DefaultCameraFacingYawDegrees;
            if (_gridA != null)
            {
                int gx = Mathf.FloorToInt(worldPos.x / KharDunCenarioAGridData.TileSizeMeters);
                int gy = (KharDunCenarioAGridData.Height - 1) - Mathf.FloorToInt(worldPos.z / KharDunCenarioAGridData.TileSizeMeters);
                if (gx < 0 || gy < 0 || gx >= KharDunCenarioAGridData.Width || gy >= KharDunCenarioAGridData.Height)
                    return false;
                yaw = TreasureChestApproachFacing.ComputeYawDegrees(
                    _gridA.Walkable, KharDunCenarioAGridData.Width, KharDunCenarioAGridData.Height, gx, gy);
                return true;
            }
            if (_gridB != null)
            {
                int gx = Mathf.FloorToInt(worldPos.x / KharDunCenarioBGridData.TileSizeMeters);
                int gy = (KharDunCenarioBGridData.Height - 1) - Mathf.FloorToInt(worldPos.z / KharDunCenarioBGridData.TileSizeMeters);
                if (gx < 0 || gy < 0 || gx >= KharDunCenarioBGridData.Width || gy >= KharDunCenarioBGridData.Height)
                    return false;
                bool bridgeUp = Session?.Chapter01Trilogy != null && Session.Chapter01Trilogy.CenarioBCrystalBridgeMaterialized;
                bool[,] walkable = _gridB.WalkableBase;
                if (bridgeUp)
                {
                    walkable = new bool[KharDunCenarioBGridData.Width, KharDunCenarioBGridData.Height];
                    for (int x = 0; x < KharDunCenarioBGridData.Width; x++)
                    for (int y = 0; y < KharDunCenarioBGridData.Height; y++)
                        walkable[x, y] = _gridB.IsWalkable(x, y, true);
                }
                yaw = TreasureChestApproachFacing.ComputeYawDegrees(
                    walkable, KharDunCenarioBGridData.Width, KharDunCenarioBGridData.Height, gx, gy);
                return true;
            }
            if (_gridC != null)
            {
                if (!KharDunCenarioCGridData.TryWorldToCell(worldPos.x, worldPos.z, out int gx, out int gy))
                    return false;
                yaw = TreasureChestApproachFacing.ComputeYawDegrees(
                    _gridC.Walkable, KharDunCenarioCGridData.Width, KharDunCenarioCGridData.Height, gx, gy);
                return true;
            }
            return false;
        }

        /// <summary>
        /// Posição de cantinho ("de cantinho" encostado nas paredes rochosas # externas da caverna)
        /// para cada um dos 4 agrupamentos de cristal decorativos do Cenário B, mantendo os 4 Pilares livres.
        /// </summary>
        public static bool TryResolveCenarioBCrystalCornerPosition(string pillarSocketName, out Vector3 cornerWorldPos, out float cornerYawDegrees)
        {
            cornerWorldPos = Vector3.zero;
            cornerYawDegrees = 0f;
            if (string.IsNullOrEmpty(pillarSocketName)) return false;

            switch (pillarSocketName)
            {
                case "Socket_PuzzlePillar_NE":
                    // Canto 90° entre paredes CavernWall (32,6) e (33,7) — 4,6 m longe do pilar NE
                    cornerWorldPos = new Vector3(52.35f, KharDunCenarioBGridData.StepToWorldY(1), 39.55f);
                    cornerYawDegrees = 225f;
                    return true;
                case "Socket_PuzzlePillar_SE":
                    // Canto 90° entre paredes CavernWall (32,25) e (33,24) — 4,6 m longe do pilar SE
                    cornerWorldPos = new Vector3(52.35f, KharDunCenarioBGridData.StepToWorldY(1), 11.65f);
                    cornerYawDegrees = 315f;
                    return true;
                case "Socket_PuzzlePillar_NW":
                    // Canto 90° entre paredes CavernWall (8,7) e (7,8) — 4,6 m longe do pilar NW
                    cornerWorldPos = new Vector3(13.25f, KharDunCenarioBGridData.StepToWorldY(1), 37.95f);
                    cornerYawDegrees = 135f;
                    return true;
                case "Socket_PuzzlePillar_SW":
                    // Canto 90° entre paredes CavernWall (8,24) e (7,23) — 4,6 m longe do pilar SW
                    cornerWorldPos = new Vector3(13.25f, KharDunCenarioBGridData.StepToWorldY(1), 13.25f);
                    cornerYawDegrees = 45f;
                    return true;
                default:
                    return false;
            }
        }

        public static Material ResolveCrystalClusterPbrMaterial(string variant)
        {
            bool isViolet = string.Equals(variant, "violet", StringComparison.OrdinalIgnoreCase);
            bool isAmber = string.Equals(variant, "amber", StringComparison.OrdinalIgnoreCase);

            if (isViolet && _cachedCrystalClusterVioletMat != null) return _cachedCrystalClusterVioletMat;
            if (isAmber && _cachedCrystalClusterAmberMat != null) return _cachedCrystalClusterAmberMat;
            if (!isViolet && !isAmber && _cachedCrystalClusterCyanMat != null) return _cachedCrystalClusterCyanMat;

            var shader = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            if (shader == null) return null;

            var albedo = Resources.Load<Texture2D>("Textures/KharDun/prop_crystal_cluster_albedo");
            var normal = Resources.Load<Texture2D>("Textures/KharDun/prop_crystal_cluster_normal");
            var emissiveMask = Resources.Load<Texture2D>("Textures/KharDun/prop_crystal_cluster_emissive") ?? albedo;

            var mat = new Material(shader)
            {
                name = isViolet ? "PD_CrystalCluster_PBR_Violet" : (isAmber ? "PD_CrystalCluster_PBR_Amber" : "PD_CrystalCluster_PBR_Cyan"),
                enableInstancing = true
            };

            if (albedo != null)
            {
                if (mat.HasProperty("_BaseMap")) mat.SetTexture("_BaseMap", albedo);
                if (mat.HasProperty("_MainTex")) mat.SetTexture("_MainTex", albedo);
            }
            if (normal != null && mat.HasProperty("_BumpMap"))
            {
                mat.SetTexture("_BumpMap", normal);
                if (mat.HasProperty("_BumpScale")) mat.SetFloat("_BumpScale", 1.28f);
                mat.EnableKeyword("_NORMALMAP");
            }

            Color baseTint = isViolet
                ? new Color(0.95f, 0.86f, 1.0f, 1f)
                : (isAmber ? new Color(1.0f, 0.88f, 0.70f, 1f) : new Color(0.84f, 0.97f, 1.0f, 1f));
            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", baseTint);
            if (mat.HasProperty("_Color")) mat.SetColor("_Color", baseTint);
            if (mat.HasProperty("_Metallic")) mat.SetFloat("_Metallic", 0.16f);
            if (mat.HasProperty("_Smoothness")) mat.SetFloat("_Smoothness", 0.88f);

            if (mat.HasProperty("_EmissionColor"))
            {
                mat.EnableKeyword("_EMISSION");
                mat.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
                // Máscara emissiva UV-matched: mantém a base vulcânica escura e acende as pontas cristalinas em HDR!
                if (emissiveMask != null && mat.HasProperty("_EmissionMap"))
                    mat.SetTexture("_EmissionMap", emissiveMask);
                Color emCol = isViolet
                    ? new Color(1.48f, 0.56f, 2.25f)
                    : (isAmber ? new Color(2.05f, 0.96f, 0.24f) : new Color(0.32f, 1.65f, 2.25f));
                mat.SetColor("_EmissionColor", emCol);
            }

            if (isViolet) _cachedCrystalClusterVioletMat = mat;
            else if (isAmber) _cachedCrystalClusterAmberMat = mat;
            else _cachedCrystalClusterCyanMat = mat;
            return mat;
        }

        /// <summary>
        /// Material PBR cristalino facetado (`khardun_crystal_gem_albedo` + `_normal` + `_emissive`) com brilho HDR
        /// para pedestais, cristais de trilha (Zona A), difusores da ponte de cristal (Cenário B) e cristais sem textura.
        /// </summary>
        public static Material ResolveFacetedCrystalGemPbrMaterial(string variant)
        {
            bool isViolet = string.Equals(variant, "violet", StringComparison.OrdinalIgnoreCase);
            bool isAmber = string.Equals(variant, "amber", StringComparison.OrdinalIgnoreCase);

            if (isViolet && _cachedCrystalGemVioletMat != null) return _cachedCrystalGemVioletMat;
            if (isAmber && _cachedCrystalGemAmberMat != null) return _cachedCrystalGemAmberMat;
            if (!isViolet && !isAmber && _cachedCrystalGemCyanMat != null) return _cachedCrystalGemCyanMat;

            var shader = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            if (shader == null) return null;

            var albedo = Resources.Load<Texture2D>("Textures/KharDun/khardun_crystal_gem_albedo");
            var normal = Resources.Load<Texture2D>("Textures/KharDun/khardun_crystal_gem_normal");
            var emissive = Resources.Load<Texture2D>("Textures/KharDun/khardun_crystal_gem_emissive") ?? albedo;

            var mat = new Material(shader)
            {
                name = isViolet ? "PD_CrystalGem_PBR_Violet" : (isAmber ? "PD_CrystalGem_PBR_Amber" : "PD_CrystalGem_PBR_Cyan"),
                enableInstancing = true
            };

            if (albedo != null)
            {
                if (mat.HasProperty("_BaseMap")) mat.SetTexture("_BaseMap", albedo);
                if (mat.HasProperty("_MainTex")) mat.SetTexture("_MainTex", albedo);
            }
            if (normal != null && mat.HasProperty("_BumpMap"))
            {
                mat.SetTexture("_BumpMap", normal);
                if (mat.HasProperty("_BumpScale")) mat.SetFloat("_BumpScale", 1.32f);
                mat.EnableKeyword("_NORMALMAP");
            }

            Color baseTint = isViolet
                ? new Color(0.86f, 0.56f, 1.00f, 1f)
                : (isAmber ? new Color(1.00f, 0.72f, 0.28f, 1f) : new Color(0.48f, 0.94f, 1.00f, 1f));
            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", baseTint);
            if (mat.HasProperty("_Color")) mat.SetColor("_Color", baseTint);
            if (mat.HasProperty("_Metallic")) mat.SetFloat("_Metallic", 0.18f);
            if (mat.HasProperty("_Smoothness")) mat.SetFloat("_Smoothness", 0.91f);

            if (mat.HasProperty("_EmissionColor"))
            {
                mat.EnableKeyword("_EMISSION");
                mat.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
                if (emissive != null && mat.HasProperty("_EmissionMap"))
                    mat.SetTexture("_EmissionMap", emissive);
                Color emCol = isViolet
                    ? new Color(1.42f, 0.52f, 2.28f)
                    : (isAmber ? new Color(2.15f, 0.92f, 0.18f) : new Color(0.28f, 1.58f, 2.25f));
                mat.SetColor("_EmissionColor", emCol);
            }

            if (isViolet) _cachedCrystalGemVioletMat = mat;
            else if (isAmber) _cachedCrystalGemAmberMat = mat;
            else _cachedCrystalGemCyanMat = mat;
            return mat;
        }

        public static Material ResolveCrystalLanternPbrMaterial(string variant)
        {
            bool isViolet = string.Equals(variant, "violet", StringComparison.OrdinalIgnoreCase);
            bool isAmber = string.Equals(variant, "amber", StringComparison.OrdinalIgnoreCase);

            if (isViolet && _cachedCrystalLanternVioletMat != null) return _cachedCrystalLanternVioletMat;
            if (isAmber && _cachedCrystalLanternAmberMat != null) return _cachedCrystalLanternAmberMat;
            if (!isViolet && !isAmber && _cachedCrystalLanternCyanMat != null) return _cachedCrystalLanternCyanMat;

            var shader = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            if (shader == null) return null;

            var albedo = Resources.Load<Texture2D>("Textures/KharDun/prop_crystal_lantern_albedo");
            var normal = Resources.Load<Texture2D>("Textures/KharDun/prop_crystal_lantern_normal");
            var emissive = Resources.Load<Texture2D>("Textures/KharDun/prop_crystal_lantern_emissive");

            var mat = new Material(shader)
            {
                name = isViolet ? "PD_CrystalLantern_PBR_Violet" : (isAmber ? "PD_CrystalLantern_PBR_Amber" : "PD_CrystalLantern_PBR_Cyan"),
                enableInstancing = true
            };
            if (albedo != null)
            {
                if (mat.HasProperty("_BaseMap")) mat.SetTexture("_BaseMap", albedo);
                if (mat.HasProperty("_MainTex")) mat.SetTexture("_MainTex", albedo);
            }
            if (normal != null && mat.HasProperty("_BumpMap"))
            {
                mat.SetTexture("_BumpMap", normal);
                if (mat.HasProperty("_BumpScale")) mat.SetFloat("_BumpScale", 1.15f);
                mat.EnableKeyword("_NORMALMAP");
            }
            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", Color.white);
            if (mat.HasProperty("_Metallic")) mat.SetFloat("_Metallic", 0.32f);
            if (mat.HasProperty("_Smoothness")) mat.SetFloat("_Smoothness", 0.68f);

            if (mat.HasProperty("_EmissionColor"))
            {
                mat.EnableKeyword("_EMISSION");
                mat.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
                if (emissive != null && mat.HasProperty("_EmissionMap"))
                    mat.SetTexture("_EmissionMap", emissive);
                Color emCol = isViolet
                    ? new Color(1.65f, 0.72f, 2.35f)
                    : (isAmber ? new Color(2.35f, 1.18f, 0.32f) : new Color(0.45f, 1.85f, 2.40f));
                mat.SetColor("_EmissionColor", emCol);
            }

            if (isViolet) _cachedCrystalLanternVioletMat = mat;
            else if (isAmber) _cachedCrystalLanternAmberMat = mat;
            else _cachedCrystalLanternCyanMat = mat;
            return mat;
        }

        private static Material ResolveDestinyCrystalPbrMaterial()
        {
            if (_cachedDestinyCrystalMat != null) return _cachedDestinyCrystalMat;
            var shader = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            if (shader == null) return null;

            var albedo = Resources.Load<Texture2D>("Textures/KharDun/cristal_destino_01_albedo")
                      ?? Resources.Load<Texture2D>("Textures/KharDun/khardun_crystal_gem_albedo");
            var normal = Resources.Load<Texture2D>("Textures/KharDun/cristal_destino_01_normal")
                      ?? Resources.Load<Texture2D>("Textures/KharDun/khardun_crystal_gem_normal");
            var emissive = Resources.Load<Texture2D>("Textures/KharDun/cristal_destino_01_emissive")
                        ?? Resources.Load<Texture2D>("Textures/KharDun/khardun_crystal_gem_emissive");

            var mat = new Material(shader) { name = "PD_DestinyCrystal_PBR", enableInstancing = true };
            if (albedo != null)
            {
                if (mat.HasProperty("_BaseMap")) mat.SetTexture("_BaseMap", albedo);
                if (mat.HasProperty("_MainTex")) mat.SetTexture("_MainTex", albedo);
            }
            if (normal != null && mat.HasProperty("_BumpMap"))
            {
                mat.SetTexture("_BumpMap", normal);
                if (mat.HasProperty("_BumpScale")) mat.SetFloat("_BumpScale", 1.25f);
                mat.EnableKeyword("_NORMALMAP");
            }
            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", new Color(0.76f, 1.0f, 0.84f, 1f));
            if (mat.HasProperty("_Metallic")) mat.SetFloat("_Metallic", 0.22f);
            if (mat.HasProperty("_Smoothness")) mat.SetFloat("_Smoothness", 0.92f);
            if (mat.HasProperty("_EmissionColor"))
            {
                mat.EnableKeyword("_EMISSION");
                mat.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
                if (emissive != null && mat.HasProperty("_EmissionMap"))
                    mat.SetTexture("_EmissionMap", emissive);
                mat.SetColor("_EmissionColor", new Color(0.18f, 1.85f, 0.78f));
            }
            _cachedDestinyCrystalMat = mat;
            return mat;
        }

        public static Material ResolveCrystalPedestalBasePbrMaterial()
        {
            if (_cachedCrystalPedestalBaseMat != null) return _cachedCrystalPedestalBaseMat;
            var shader = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            if (shader == null) return null;

            var albedo = Resources.Load<Texture2D>("Textures/KharDun/prop_crystal_pedestal_albedo")
                      ?? Resources.Load<Texture2D>("Textures/KharDun/khardun_cavern_wall_strata_albedo");
            var normal = Resources.Load<Texture2D>("Textures/KharDun/prop_crystal_pedestal_normal")
                      ?? Resources.Load<Texture2D>("Textures/KharDun/khardun_cavern_wall_strata_normal");

            var mat = new Material(shader) { name = "PD_CrystalPedestalBase_PBR", enableInstancing = true };
            if (albedo != null)
            {
                if (mat.HasProperty("_BaseMap")) mat.SetTexture("_BaseMap", albedo);
                if (mat.HasProperty("_MainTex")) mat.SetTexture("_MainTex", albedo);
            }
            if (normal != null && mat.HasProperty("_BumpMap"))
            {
                mat.SetTexture("_BumpMap", normal);
                if (mat.HasProperty("_BumpScale")) mat.SetFloat("_BumpScale", 1.20f);
                mat.EnableKeyword("_NORMALMAP");
            }
            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", new Color(0.88f, 0.90f, 0.95f, 1f));
            if (mat.HasProperty("_Metallic")) mat.SetFloat("_Metallic", 0.16f);
            if (mat.HasProperty("_Smoothness")) mat.SetFloat("_Smoothness", 0.40f);
            _cachedCrystalPedestalBaseMat = mat;
            return mat;
        }

        private static bool IsInsideCuratedVisualOnlyDressing(Transform tr)
        {
            for (Transform cur = tr; cur != null; cur = cur.parent)
            {
                if (cur.name.IndexOf("CavernVisualOnly", StringComparison.OrdinalIgnoreCase) >= 0)
                    return true;
            }
            return false;
        }

        private static bool IsCrystalPropName(string lowerName)
        {
            if (string.IsNullOrEmpty(lowerName)) return false;
            if (lowerName.StartsWith("light_", StringComparison.Ordinal)
                || lowerName.StartsWith("socket_", StringComparison.Ordinal)
                || lowerName.StartsWith("vfx_", StringComparison.Ordinal)
                || lowerName.StartsWith("03_", StringComparison.Ordinal)
                || lowerName.StartsWith("04_", StringComparison.Ordinal))
                return false;
            return lowerName.Contains("crystal") || lowerName.Contains("cristal");
        }

        /// <summary>
        /// Garante que TODOS os cristais de Khar-Dûn (Cenário A, Cenário B e Cenário C — clusters, pedestais,
        /// lanternas, ponte de cristal, cristais de trilha e cristais do destino) tenham textura PBR real,
        /// normal map e brilho emissivo HDR mineral (acabando com cristais foscos/sem textura).
        /// Também no Cenário B encosta os 4 cristais colados aos Pilares nos cantinhos das paredes.
        /// </summary>
        private void NormalizeCrystalClusterPropsOnScene()
        {
            var socketsRoot = GetSocketsRoot();
            var pillarSockets = new List<Transform>();
            Transform portalSocket = null;
            if (socketsRoot != null)
            {
                foreach (Transform child in socketsRoot.transform)
                {
                    if (child.name.StartsWith("Socket_PuzzlePillar_", StringComparison.Ordinal))
                        pillarSockets.Add(child);
                    else if (child.name == "Socket_Portal_ToCenarioC" || child.name == "Socket_CaveEntrance_ToCenarioB")
                        portalSocket = child;
                }
            }

            var allTransforms = FindObjectsByType<Transform>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
            var claimedPillars = new HashSet<string>(StringComparer.Ordinal);
            var upgradedRenderers = new HashSet<int>();

            for (int i = 0; i < allTransforms.Length; i++)
            {
                var tr = allTransforms[i];
                if (tr == null) continue;
                // Props AAA curados (AureaNexo, VaelMora, KharDun 5x) já recebem PBR dedicado em KharDunCenarioCExpansionBuilder
                if (IsInsideCuratedVisualOnlyDressing(tr)) continue;
                string low = tr.name.ToLowerInvariant();
                if (!IsCrystalPropName(low)) continue;

                bool isCluster = low.StartsWith("prop_crystal_cluster", StringComparison.Ordinal)
                                 || low.StartsWith("za_prop_crystal_cluster", StringComparison.Ordinal)
                                 || low.StartsWith("cavc_exp_crystal", StringComparison.Ordinal);
                bool isPedestal = low.StartsWith("prop_crystal_pedestal", StringComparison.Ordinal);
                bool isLantern = low.StartsWith("prop_crystal_lantern", StringComparison.Ordinal);
                bool isDestiny01 = low.StartsWith("cristal_destino_01", StringComparison.Ordinal);
                bool isDestiny02 = low.StartsWith("cristal_destino_02", StringComparison.Ordinal);
                bool isBridge = low.StartsWith("cavern_crystal_bridge", StringComparison.Ordinal);
                bool isZoneATrail = low.StartsWith("za_cristal", StringComparison.Ordinal)
                                    || low.StartsWith("prop_orange_crystal", StringComparison.Ordinal);

                // Pula filhos diretos de uma raiz de cristal já tratada (evita reprocessar sub-nós)
                if (tr.parent != null && IsCrystalPropName(tr.parent.name.ToLowerInvariant()))
                    continue;

                // 1. No Cenário B, tira os clusters que estavam grudados na base dos 4 Pilares e encosta no cantinho da parede!
                if (isCluster && SceneKind == KharDunSceneKind.CenarioB_CavernaDos4Pilares && pillarSockets.Count > 0)
                {
                    Transform nearestPillar = null;
                    float nearestDist = 4.2f;
                    Vector2 cPos2 = new Vector2(tr.position.x, tr.position.z);
                    for (int p = 0; p < pillarSockets.Count; p++)
                    {
                        var ps = pillarSockets[p];
                        if (ps == null || claimedPillars.Contains(ps.name)) continue;
                        float d = Vector2.Distance(cPos2, new Vector2(ps.position.x, ps.position.z));
                        if (d < nearestDist)
                        {
                            nearestDist = d;
                            nearestPillar = ps;
                        }
                    }

                    if (nearestPillar != null && TryResolveCenarioBCrystalCornerPosition(nearestPillar.name, out Vector3 cornerPos, out float cornerYaw))
                    {
                        claimedPillars.Add(nearestPillar.name);

                        var mfCheck = tr.GetComponentInChildren<MeshFilter>();
                        if (mfCheck != null && mfCheck.sharedMesh != null && mfCheck.sharedMesh.name.StartsWith("Combined Mesh", StringComparison.Ordinal))
                        {
                            var freshPrefab = Resources.Load<GameObject>("Models/KharDun/prop_crystal_cluster");
                            if (freshPrefab != null)
                            {
                                var clone = Instantiate(freshPrefab, tr.parent);
                                clone.name = tr.name + "_Corner";
                                clone.transform.localScale = tr.localScale;
                                tr.gameObject.SetActive(false);
                                tr = clone.transform;
                            }
                        }

                        tr.rotation = Quaternion.Euler(0f, cornerYaw, 0f);
                        Physics.SyncTransforms();
                        var preRends = tr.GetComponentsInChildren<Renderer>(true);
                        if (preRends.Length > 0)
                        {
                            Bounds b = preRends[0].bounds;
                            for (int r = 1; r < preRends.Length; r++) b.Encapsulate(preRends[r].bounds);
                            if (b.size.y > 1.28f)
                                tr.localScale *= (1.22f / b.size.y);
                        }

                        float groundY = HeroRuntimeSpawnAndLocomotion.SampleGroundY(cornerPos, cornerPos.y, tr);
                        tr.position = new Vector3(cornerPos.x, groundY, cornerPos.z);
                        Physics.SyncTransforms();
                        var postRends = tr.GetComponentsInChildren<Renderer>(true);
                        if (postRends.Length > 0)
                        {
                            Bounds b = postRends[0].bounds;
                            for (int r = 1; r < postRends.Length; r++) b.Encapsulate(postRends[r].bounds);
                            tr.position += new Vector3(0f, (groundY - 0.06f) - b.min.y, 0f);
                        }
                    }
                }

                // 2. Define variante cromática harmonizada por cenário / proximidade de portal
                bool nearPortal = portalSocket != null &&
                    Vector2.Distance(new Vector2(tr.position.x, tr.position.z), new Vector2(portalSocket.position.x, portalSocket.position.z)) < 10.5f;
                bool isBossZoneC = SceneKind == KharDunSceneKind.CenarioC_CidadeDoKoorEColosso && tr.position.x < -110f;
                string variant = nearPortal
                    ? "violet"
                    : (isBossZoneC
                        ? "violet"
                        : (low.StartsWith("prop_orange_crystal", StringComparison.Ordinal)
                            ? "amber"
                            : (SceneKind == KharDunSceneKind.CenarioA_CrateraDaNave && !low.StartsWith("za_cristal", StringComparison.Ordinal)
                                ? "amber"
                                : "cyan")));

                var renderers = tr.GetComponentsInChildren<MeshRenderer>(true);
                for (int r = 0; r < renderers.Length; r++)
                {
                    var mr = renderers[r];
                    if (mr == null || !upgradedRenderers.Add(Unity67IdCompat.LegacyInstanceId(mr))) continue;

                    if (isCluster)
                    {
                        var pbrMat = ResolveCrystalClusterPbrMaterial(variant);
                        if (pbrMat != null) mr.sharedMaterial = pbrMat;
                        continue;
                    }

                    if (isLantern)
                    {
                        var lanternMat = ResolveCrystalLanternPbrMaterial(variant);
                        if (lanternMat != null) mr.sharedMaterial = lanternMat;
                        continue;
                    }

                    if (isDestiny01)
                    {
                        var destMat = ResolveDestinyCrystalPbrMaterial();
                        if (destMat != null) mr.sharedMaterial = destMat;
                        continue;
                    }

                    if (isZoneATrail)
                    {
                        var gemMat = ResolveFacetedCrystalGemPbrMaterial(variant);
                        if (gemMat != null) mr.sharedMaterial = gemMat;
                        continue;
                    }

                    // prop_crystal_pedestal usa atlas único de pedra vulcânica esculpida com veios ciano (prop_crystal_pedestal_albedo);
                    // antes, o match por nome de material contendo "crystal" pintava o pedestal inteiro de gema roxa!
                    if (isPedestal)
                    {
                        var baseMat = ResolveCrystalPedestalBasePbrMaterial();
                        if (baseMat != null) mr.sharedMaterial = baseMat;
                        continue;
                    }

                    if (isDestiny02 || isBridge)
                    {
                        var mats = mr.sharedMaterials;
                        if (mats == null || mats.Length == 0) continue;
                        bool changed = false;
                        for (int m = 0; m < mats.Length; m++)
                        {
                            var sm = mats[m];
                            string mn = sm != null ? sm.name.ToLowerInvariant() : string.Empty;
                            bool isCrystalSlot = mn.Contains("chalcedony")
                                                 || mn.Contains("crystal")
                                                 || mn.Contains("glacier")
                                                 || mn.Contains("facet")
                                                 || mn.Contains("cristal")
                                                 || sm == null;

                            if (isCrystalSlot)
                            {
                                var gemMat = ResolveFacetedCrystalGemPbrMaterial(isBridge ? "cyan" : variant);
                                if (gemMat != null) { mats[m] = gemMat; changed = true; }
                            }
                        }
                        if (changed) mr.sharedMaterials = mats;
                        continue;
                    }

                    // Fallback para qualquer outro cristal sem textura ou sem emissão HDR
                    var curMat = mr.sharedMaterial;
                    bool missingTex = curMat == null
                                      || (curMat.HasProperty("_BaseMap") && curMat.GetTexture("_BaseMap") == null)
                                      || curMat.name.StartsWith("Mat_ZoneA_Crystal", StringComparison.OrdinalIgnoreCase);
                    bool missingGlow = curMat != null && !curMat.IsKeywordEnabled("_EMISSION")
                                       && (curMat.shader == null || !curMat.shader.name.Contains("CrystalFaceted"));
                    if (missingTex || missingGlow)
                    {
                        var gemMat = ResolveFacetedCrystalGemPbrMaterial(variant);
                        if (gemMat != null) mr.sharedMaterial = gemMat;
                    }
                }
            }
        }

        /// <summary>
        /// Alinha a Nave ANU acidentada na Cratera da Nave (nivelada com o solo, sem inclinação torta/flutuando),
        /// garante suas texturas PBR 2K e remove fogueiras (<c>ZA_Fogo_Nave_*</c>) e cristais deslocados próximos à nave.
        /// Mantém intacta a fogueira legítima do Acampamento sul (<c>ZA_Fogueira_Acampamento</c>).
        /// </summary>
        private void AlignCrashedShipAndClearNearbyFiresAndCrystals()
        {
            const float ShipCrystalClearRadius = 24.0f;

            var shipGo = GameObject.Find("crashed_ship_anu") ?? GameObject.Find("CrashedShip_ANU");
            Transform shipSock = FindSocket("Socket_CrashedShip");
            Vector3 shipAnchor = shipGo != null
                ? shipGo.transform.position
                : (shipSock != null ? shipSock.position : new Vector3(20.8f, 0f, 88.0f));

            if (shipGo != null)
            {
                KharDunMonsterVisuals.ApplyKharDunMonsterTexturesIfUntextured(shipGo, "Models/KharDun/crashed_ship_anu");

                // Alinha a nave na horizontal (pitch 0°, roll 0°, mantendo o yaw canônico ~118° da cratera)
                float yaw = shipSock != null ? 118f : shipGo.transform.eulerAngles.y;
                shipGo.transform.rotation = Quaternion.Euler(0f, yaw, 0f);
                Physics.SyncTransforms();

                // Assenta firmemente a base do casco no terreno real da cratera (sem vão flutuando embaixo)
                var rends = shipGo.GetComponentsInChildren<Renderer>(true);
                if (rends != null && rends.Length > 0)
                {
                    Bounds b = rends[0].bounds;
                    for (int i = 1; i < rends.Length; i++)
                        if (rends[i] != null) b.Encapsulate(rends[i].bounds);

                    float fallbackY = shipSock != null ? shipSock.position.y : 0f;
                    float groundY = HeroRuntimeSpawnAndLocomotion.SampleGroundY(
                        new Vector3(b.center.x, fallbackY, b.center.z),
                        fallbackY,
                        shipGo.transform);
                    float targetY = groundY - 0.18f;
                    shipGo.transform.position += Vector3.up * (targetY - b.min.y);
                    Physics.SyncTransforms();
                }

                shipAnchor = shipGo.transform.position;
            }

            // Remove todas as fogueiras/anéis de pedra (ZA_Fogo_Nave_*) ao redor da nave e cristais próximos
            var allTransforms = FindObjectsByType<Transform>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
            for (int i = 0; i < allTransforms.Length; i++)
            {
                var tr = allTransforms[i];
                if (tr == null) continue;
                string n = tr.name;
                if (n.StartsWith("ZA_Fogo_Nave_", StringComparison.OrdinalIgnoreCase))
                {
                    tr.gameObject.SetActive(false);
                    continue;
                }

                string low = n.ToLowerInvariant();
                bool isCrystal = low.Contains("prop_crystal_cluster")
                              || low.Contains("prop_crystal_pedestal")
                              || low.Contains("prop_orange_crystal")
                              || low.Contains("prop_crystal_lantern");
                if (!isCrystal) continue;
                if (n.StartsWith("Phase2Col_", StringComparison.OrdinalIgnoreCase) || IsUnderInstancedPropColliders(tr))
                    continue;
                if (tr.GetComponentInParent<CheckpointMonolithVisual>() != null) continue;
                if (n.StartsWith("Socket_", StringComparison.Ordinal)) continue;
                if (tr.parent != null && tr.parent.name.IndexOf("crystal", StringComparison.OrdinalIgnoreCase) >= 0)
                    continue;

                float distXZ = Vector2.Distance(
                    new Vector2(tr.position.x, tr.position.z),
                    new Vector2(shipAnchor.x, shipAnchor.z));
                if (distXZ <= ShipCrystalClearRadius)
                    tr.gameObject.SetActive(false);
            }
        }

        private static bool IsUnderInstancedPropColliders(Transform tr)
        {
            for (Transform cur = tr; cur != null; cur = cur.parent)
            {
                if (cur.name.Equals(KharDunZoneAPhase2StoryDresser.InstancedCollidersRootName, StringComparison.Ordinal))
                    return true;
            }
            return false;
        }

        /// <summary>
        /// Remove props decorativos errados de cristal (`prop_crystal_pedestal` / `prop_crystal_cluster` próximos)
        /// que estavam ocupando o lugar de Checkpoints (ex.: Junção, Cenário B/C) e garante o modelo 3D oficial
        /// do Checkpoint (`PD_CheckpointMonolith` / `base_checkpoint_anu`) com colisor clicável em TODOS os sockets.
        /// </summary>
        private void EnsureOfficialCheckpointVisualsOnScene()
        {
            var socketsRoot = GetSocketsRoot();
            if (socketsRoot == null) return;

            var cpSockets = new List<Transform>();
            foreach (Transform child in socketsRoot.transform)
            {
                if (child.name.StartsWith("Socket_Checkpoint_", StringComparison.Ordinal))
                    cpSockets.Add(child);
            }
            if (cpSockets.Count == 0) return;

            bool removedWrongPlaceholder = false;
            var allTransforms = FindObjectsByType<Transform>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
            for (int i = 0; i < allTransforms.Length; i++)
            {
                var tr = allTransforms[i];
                if (tr == null) continue;
                string low = tr.name.ToLowerInvariant();
                bool isCrystalPedestal = low.Contains("prop_crystal_pedestal");
                bool isCrystalCluster = low.Contains("prop_crystal_cluster");
                if (!isCrystalPedestal && !isCrystalCluster) continue;
                if (tr.name.StartsWith("Phase2Col_", StringComparison.OrdinalIgnoreCase) || IsUnderInstancedPropColliders(tr))
                    continue;
                if (tr.GetComponentInParent<CheckpointMonolithVisual>() != null) continue;
                if (tr.name.StartsWith("Socket_", StringComparison.Ordinal)) continue;

                // Só desativa instâncias raiz do prop errado próximas de um Socket_Checkpoint_*
                if (tr.parent != null && (tr.parent.name.ToLowerInvariant().Contains("prop_crystal_pedestal") ||
                                          tr.parent.name.ToLowerInvariant().Contains("prop_crystal_cluster")))
                    continue;

                float maxDist = isCrystalPedestal ? 4.5f : 5.0f;
                for (int s = 0; s < cpSockets.Count; s++)
                {
                    float d = Vector2.Distance(
                        new Vector2(tr.position.x, tr.position.z),
                        new Vector2(cpSockets[s].position.x, cpSockets[s].position.z));
                    if (d <= maxDist)
                    {
                        tr.gameObject.SetActive(false);
                        removedWrongPlaceholder = true;
                        break;
                    }
                }
            }

            GameObject cpPrefab = Resources.Load<GameObject>(CheckpointMonolithVisual.PrefabResourcePath)
                                  ?? Resources.Load<GameObject>("Models/Stage01Props/base_checkpoint_anu")
                                  ?? Resources.Load<GameObject>("Models/Props/checkpoint_disc_anu");

            bool addedCheckpointCollider = false;
            for (int i = 0; i < cpSockets.Count; i++)
            {
                Transform cpSock = cpSockets[i];
                if (_gridC != null
                    && KharDunCenarioCGridData.TryWorldToCell(cpSock.position.x, cpSock.position.z, out int cgx, out int cgy)
                    && _gridC.IsBossFightCell(cgx, cgy))
                    continue; // nunca instala checkpoint dentro da câmara do Colosso
                if (CheckpointMonolithVisual.FindOn(cpSock) == null && cpPrefab != null)
                {
                    var inst = Instantiate(cpPrefab, cpSock, false);
                    inst.name = CheckpointMonolithVisual.InstanceName;
                    inst.transform.localPosition = new Vector3(0f, -0.04f, 0f);
                    inst.transform.localRotation = Quaternion.identity;
                    inst.transform.localScale = Vector3.one;
                    if (cpPrefab.GetComponentInChildren<CheckpointMonolithVisual>(true) == null)
                    {
                        var mono = inst.GetComponent<CheckpointMonolithVisual>() ?? inst.AddComponent<CheckpointMonolithVisual>();
                        AAAVisualMaterialUpgrader.UpgradeInstantiatedModel(inst, cpPrefab.name);
                        _ = mono;
                    }
                }

                // Garante colisor sólido na base (na layer WorldObstacle para não bloquear cliques de GroundPick)
                if (cpSock.GetComponentInChildren<Collider>(true) == null)
                {
                    int obstacleLayer = SolidWorldPropColliders.ObstacleLayerIndex;
                    if (obstacleLayer > 0)
                        cpSock.gameObject.layer = obstacleLayer;
                    var box = cpSock.gameObject.AddComponent<BoxCollider>();
                    box.center = new Vector3(0f, 1.15f, 0f);
                    box.size = new Vector3(1.5f, 2.4f, 1.5f);
                    addedCheckpointCollider = true;
                }
            }

            if (removedWrongPlaceholder || addedCheckpointCollider)
                RefreshPropNavigationBlocks();
        }

        /// <summary>Monólitos de checkpoint: acesos se o checkpoint já foi ativado neste save.</summary>
        private void SyncCheckpointMonoliths(bool instant)
        {
            var socketsRoot = GameObject.Find("06_Gameplay_Sockets_And_Triggers") ?? GameObject.Find("05_Gameplay_Sockets_And_Triggers");
            if (socketsRoot == null) return;
            var prog = Session?.Chapter01Trilogy;
            foreach (Transform child in socketsRoot.transform)
            {
                if (!child.name.StartsWith("Socket_Checkpoint_", StringComparison.Ordinal)) continue;
                var mono = CheckpointMonolithVisual.FindOn(child);
                if (mono == null) continue;
                bool on = prog != null && prog.ActivatedCheckpointIds != null && prog.ActivatedCheckpointIds.Contains(child.name);
                if (on != mono.IsActivated) mono.SetActivated(on, instant);
            }
        }

        private bool IsSocketDefeated(string socketName)
        {
            var prog = Session?.Chapter01Trilogy;
            if (prog == null || string.IsNullOrEmpty(socketName)) return false;
            if (socketName.StartsWith("Socket_Encounter_")) return prog.IsEncounterCleared(socketName);
            if (socketName.StartsWith("Socket_MiniBoss_") || socketName.StartsWith("Socket_General_")) return prog.IsMiniBossDefeated(socketName);
            return false;
        }

        /// <summary>
        /// Antes escondia o visual (e a luz) de encontros/Generais já gravados no save. Agora comuns e Generais
        /// sempre voltam a nascer no carregamento (EnemyRespawnRules.AlwaysSpawnOnMapLoad): o método não esconde mais
        /// esses sockets. O Boss não passa por aqui (SpawnCrabBossIfNeeded / IsColossoAlreadyDefeated).
        /// </summary>
        private void HideDefeatedEncounterVisuals()
        {
            // Sem efeito de propósito: o progresso de 1ª derrota não pode suprimir o spawn nem apagar a luz do socket.
        }

        /// <summary>
        /// Altura do piso real no spawn/load: usa <see cref="HeroRuntimeSpawnAndLocomotion.SampleGroundY"/> e, se o piso
        /// (collider de chão) estiver acima da janela aceita por ele (fallback baixo demais), sobe o herói para a superfície
        /// do chão em vez de deixá-lo enterrado. Só considera colliders de chão pisável, nunca props/telhados.
        /// </summary>
        private float SampleGroundYFromAbove(Vector3 worldPos, float fallbackY, Transform ignoreA, Transform ignoreB)
        {
            float sampled = HeroRuntimeSpawnAndLocomotion.SampleGroundY(worldPos, fallbackY, ignoreA, ignoreB);
            var hits = Physics.RaycastAll(new Vector3(worldPos.x, 80f, worldPos.z), Vector3.down, 160f,
                Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            if (hits == null || hits.Length == 0) return sampled;
            float bestGround = float.NegativeInfinity;
            for (int i = 0; i < hits.Length; i++)
            {
                var col = hits[i].collider;
                if (col == null || col.isTrigger) continue;
                Transform tr = col.transform;
                if (ignoreA != null && (tr == ignoreA || tr.IsChildOf(ignoreA))) continue;
                if (ignoreB != null && (tr == ignoreB || tr.IsChildOf(ignoreB))) continue;
                if (hits[i].normal.y < 0.45f) continue;
                if (!SolidWorldPropColliders.IsWalkableGroundCollider(col)) continue;
                if (hits[i].point.y > bestGround) bestGround = hits[i].point.y;
            }
            if (bestGround > sampled + 0.6f && bestGround < sampled + 30f)
                return bestGround;
            return sampled;
        }

        private Vector3 ResolveDefaultSpawnPoint()
        {
            if (SceneKind == KharDunSceneKind.CenarioA_CrateraDaNave && _gridA != null)
                return new Vector3(KharDunCenarioAGridData.GridToWorldX(11), _gridA.GetWorldYAt(11, 21), KharDunCenarioAGridData.GridToWorldZ(21));
            if (SceneKind == KharDunSceneKind.CenarioB_CavernaDos4Pilares && _gridB != null)
                return new Vector3(KharDunCenarioBGridData.GridToWorldX(40), _gridB.GetWorldYAt(40, 15), KharDunCenarioBGridData.GridToWorldZ(15));
            if (_gridC != null)
            {
                int sx = KharDunCenarioCGridData.LegacyOffsetX + 52;
                int sy = KharDunCenarioCGridData.LegacyOffsetY + 17;
                return new Vector3(KharDunCenarioCGridData.GridToWorldX(sx), _gridC.GetWorldYAt(sx, sy), KharDunCenarioCGridData.GridToWorldZ(sy));
            }
            return CameraFocusPoint;
        }

        private bool TryResolveReturnJourneySpawn(string returnSocketId, out Vector3 spawnPos, out float yawDegrees)
        {
            spawnPos = Vector3.zero;
            yawDegrees = 90f;
            if (string.IsNullOrEmpty(returnSocketId)) return false;

            if (SceneKind == KharDunSceneKind.CenarioB_CavernaDos4Pilares &&
                (returnSocketId == "Socket_HiddenPortal_West" || returnSocketId == "Socket_Portal_ToCenarioC" || returnSocketId == "Trigger_ToCenarioC"))
            {
                Transform portalSock = FindSocket("Socket_HiddenPortal_West")
                                       ?? FindSocket("Socket_Portal_ToCenarioC")
                                       ?? FindSocket("Trigger_ToCenarioC");
                if (portalSock != null)
                {
                    Vector3 outDir = ResolveOutwardDirectionFromPortal(portalSock);
                    spawnPos = portalSock.position + outDir * 4.2f;
                    yawDegrees = Quaternion.LookRotation(outDir, Vector3.up).eulerAngles.y;
                    return true;
                }
                if (_gridB != null)
                {
                    spawnPos = new Vector3(KharDunCenarioBGridData.GridToWorldX(8), _gridB.GetWorldYAt(8, 15), KharDunCenarioBGridData.GridToWorldZ(15));
                    yawDegrees = 90f;
                    return true;
                }
            }

            if (SceneKind == KharDunSceneKind.CenarioA_CrateraDaNave &&
                (returnSocketId == "Socket_CaveEntrance_Arch" || returnSocketId == "Socket_CaveEntrance_ToCenarioB" || returnSocketId == "Trigger_ToCenarioB"))
            {
                Transform caveSock = FindSocket("Socket_CaveEntrance_Arch")
                                     ?? FindSocket("Socket_CaveEntrance_ToCenarioB")
                                     ?? FindSocket("Trigger_ToCenarioB");
                if (caveSock != null)
                {
                    Transform shipSock = FindSocket("Socket_CrashedShip");
                    Vector3 toCrater = shipSock != null
                        ? (shipSock.position - caveSock.position)
                        : new Vector3(-1f, 0f, -0.45f);
                    toCrater.y = 0f;
                    Vector3 dir = toCrater.sqrMagnitude > 0.01f ? toCrater.normalized : new Vector3(-0.9f, 0f, -0.43f);
                    spawnPos = caveSock.position + dir * 7.5f;
                    yawDegrees = Quaternion.LookRotation(dir, Vector3.up).eulerAngles.y;
                    return true;
                }
                if (_gridA != null)
                {
                    spawnPos = new Vector3(KharDunCenarioAGridData.GridToWorldX(61), _gridA.GetWorldYAt(61, 13), KharDunCenarioAGridData.GridToWorldZ(13));
                    yawDegrees = 225f;
                    return true;
                }
            }

            return false;
        }

        private void FindSceneActors()
        {
            string heroName = SceneKind == KharDunSceneKind.CenarioA_CrateraDaNave ? "Preview_Hero_Spawn"
                : (SceneKind == KharDunSceneKind.CenarioB_CavernaDos4Pilares ? "Preview_Hero_B" : "Preview_Hero_C");
            var placeholderGo = GameObject.Find(heroName);
            Vector3 defaultSpawn = ResolveDefaultSpawnPoint();
            float defaultYaw = placeholderGo != null ? placeholderGo.transform.eulerAngles.y : 90f;

            string consumedReturnSocket = PendingReturnSpawnSocketId;
            PendingReturnSpawnSocketId = null;
            bool spawnedFromReturnJourney = TryResolveReturnJourneySpawn(consumedReturnSocket, out Vector3 returnSpawn, out float returnYaw);
            if (spawnedFromReturnJourney)
            {
                defaultSpawn = returnSpawn;
                defaultYaw = returnYaw;
            }
            // Acordou do Mundo dos Sonhos: volta à posição/rotação EXATAS de antes do Rest
            if (TryConsumeDreamReturnPose(out Vector3 dreamPos, out float dreamYaw))
            {
                defaultSpawn = dreamPos;
                defaultYaw = dreamYaw;
                spawnedFromReturnJourney = true;
            }
            // Carregou um Save Game (Continuar / 4 Slots): restaura a posição/rotação exata salva no Checkpoint ou mundo!
            bool restoredFromSavedGame = false;
            if (!spawnedFromReturnJourney && Session != null && Session.ConsumePendingRestoreExactSavedPose())
            {
                string activeSceneName = ResolveCurrentKharDunSceneName();
                bool sceneMatches = string.IsNullOrEmpty(Session.CurrentSaveSceneName)
                    || string.Equals(Session.CurrentSaveSceneName, activeSceneName, StringComparison.OrdinalIgnoreCase);
                if (sceneMatches)
                {
                    if (Mathf.Abs(Session.HeroWorldX) > 0.01f || Mathf.Abs(Session.HeroWorldZ) > 0.01f)
                    {
                        defaultSpawn = new Vector3(Session.HeroWorldX, defaultSpawn.y, Session.HeroWorldZ);
                        defaultYaw = Session.HeroYawDegrees;
                        spawnedFromReturnJourney = true;
                        restoredFromSavedGame = true;
                    }
                    else if (!string.IsNullOrWhiteSpace(Session.LastCheckpointSocketName))
                    {
                        Transform savedCp = FindSocket(Session.LastCheckpointSocketName);
                        if (savedCp != null)
                        {
                            defaultSpawn = savedCp.position;
                            defaultYaw = Session.HeroYawDegrees;
                            spawnedFromReturnJourney = true;
                            restoredFromSavedGame = true;
                        }
                    }
                }
            }
            InitializeCaveEntryState(spawnedFromReturnJourney);

            var rig = HeroRuntimeSpawnAndLocomotion.SpawnOrReplaceRuntimeHero(
                existingPlaceholder: placeholderGo,
                fallbackSpawnPos: defaultSpawn,
                fallbackYawDegrees: defaultYaw,
                session: Session,
                parent: placeholderGo != null ? placeholderGo.transform.parent : null,
                combatStance: false,
                equipWeapon: true);

            _heroActor = rig.Transform;
            ApplyCenarioAHeroRim(rig.Transform); // AAA Fase 1: contorno âmbar do entardecer (só visual)
            HeroRuntimeSpawnAndLocomotion.AuditAndHealActorRenderers(_heroActor, "KharDunHeroSpawn");
            _heroAnim = rig.AnimatorController;
            _heroWeapon = rig.WeaponController;
            _heroFootOffsetY = rig.FootOffsetY;
            _failedExtraSpawnUnitId = null;
            if (_heroActor != null && Session?.PlayerSquad != null && Session.PlayerSquad.Count > 0)
                RegisterPartyBody(_heroActor, Session.PlayerSquad[0]);

            // Garante spawn em tile andável real + altura exata do piso 3D (zero afundamento!)
            Vector3 startPos = spawnedFromReturnJourney
                ? defaultSpawn
                : (_heroActor != null ? _heroActor.position : defaultSpawn);
            bool startStandable = HeroRuntimeSpawnAndLocomotion.SnapToNearestWalkable(startPos, IsWorldPointStandable, out Vector3 validSpawn, out float gridGroundY)
                && IsWorldPointStandable(validSpawn, out gridGroundY);
            // Save/checkpoint/retorno com posição inválida (tile de grade gravado como metro, fora do mapa, dentro de rocha/duna,
            // NaN): o snap de 9,6 m pode falhar e o fallback viraria a altura do spawn padrão, deixando o herói enterrado
            // sob a rocha no "meio do nada". Nesse caso volta ao spawn padrão seguro da cena (Base / Cratera da Nave).
            if (!startStandable || float.IsNaN(validSpawn.x) || float.IsNaN(validSpawn.z) || float.IsInfinity(validSpawn.x) || float.IsInfinity(validSpawn.z))
            {
                Vector3 safeSpawn = ResolveDefaultSpawnPoint();
                HeroRuntimeSpawnAndLocomotion.SnapToNearestWalkable(safeSpawn, IsWorldPointStandable, out validSpawn, out gridGroundY);
                if (!IsWorldPointStandable(validSpawn, out float safeGridY))
                {
                    validSpawn = safeSpawn;
                    gridGroundY = safeSpawn.y;
                }
                else gridGroundY = safeGridY;
                if (spawnedFromReturnJourney)
                    Debug.LogWarning($"[KharDunSpawn] Posição salva/retorno inválida ({startPos.x:0.0}, {startPos.z:0.0}); herói reposicionado no spawn seguro ({validSpawn.x:0.0}, {validSpawn.z:0.0}).");
            }
            float realGroundY = SampleGroundYFromAbove(validSpawn, gridGroundY, _heroActor, _partnerActor);
            _currentHeroGroundY = realGroundY;
            CameraFocusPoint = new Vector3(validSpawn.x, realGroundY, validSpawn.z);
            if (_heroActor != null)
            {
                _heroActor.position = new Vector3(validSpawn.x, realGroundY + _heroFootOffsetY, validSpawn.z);
                if (spawnedFromReturnJourney)
                    _heroActor.rotation = Quaternion.Euler(0f, defaultYaw, 0f);
                BindHeroPotionAura();
            }
            AttachHeroMountRig();
            if (restoredFromSavedGame)
                PreArmNearbyCheckpointsInRange(validSpawn);

            bool partnerInParty = Session?.Chapter01Trilogy != null &&
                Session.Chapter01Trilogy.IsPartyMember(PartyCompanionIds.ValeriusKorr);
            var activeLeader = Session?.PlayerSquad != null && Session.PlayerSquad.Count > 0 ? Session.PlayerSquad[0] : null;
            bool leaderIsValerius = activeLeader != null
                && !string.IsNullOrEmpty(activeLeader.UnitId)
                && activeLeader.UnitId.IndexOf("valerius", StringComparison.OrdinalIgnoreCase) >= 0;
            if (partnerInParty && !leaderIsValerius)
            {
                var existing = CompanionEscortService.FindExistingPartnerActor(_partnerActor);
                if (existing != null && existing != _heroActor)
                {
                    CompanionEscortService.ReleaseStationaryPoses(existing);
                    _partnerActor = existing;
                    _partnerAnim = HeroRuntimeSpawnAndLocomotion.ConfigureExistingPartnerActor(
                        _partnerActor,
                        profileId: PartyCompanionIds.ValeriusLegendaryId,
                        fallbackGroundY: realGroundY,
                        footOffsetY: out _partnerFootOffsetY,
                        ignoreOther: _heroActor);
                    _partnerWeapon = ValeriusKnightIntroDirector.EquipValeriusLavaBlade(_partnerActor);
                    if (_partnerWeapon != null)
                        _partnerWeapon.AllowAutoHolster = true;
                    _partnerAnim?.EvaluateGraphStepForBatch(0.35f);
                    var valUnit = FindRosterUnitByIdOrTag("party_valerius", "valerius");
                    if (valUnit != null)
                    {
                        RegisterPartyBody(_partnerActor, valUnit);
                        SyncBodyLifeState(_partnerAnim, valUnit, instantToDead: true);
                    }
                }
                // Sempre ao lado do herói (saída da caverna, return journey, load). Antes só o
                // return journey chamava Snap, e no Cenário A o placeholder nem era adotado.
                SnapPartnerNearHero();
            }
            else if (leaderIsValerius)
            {
                // Valerius já é o corpo controlado (_heroActor): oculta qualquer NPC/placeholder duplicado dele na cena.
                var dupVal = CompanionEscortService.FindExistingPartnerActor(null);
                if (dupVal != null && dupVal != _heroActor)
                {
                    CompanionEscortService.ReleaseStationaryPoses(dupVal);
                    dupVal.gameObject.SetActive(false);
                }
            }

            // Protagonista oficial (Kael/Aelira) ou 3º membro ativo (ex.: Orion quando Kael/Valerius inicia como líder)
            EnsureProtagonistWorldActor();
            EnsurePartyBodyUnits();

            // Conecta animações Humanoid vivas em TODOS os inimigos e NPCs da cena (ZERO T-Pose!)
            AttachAmbientAnimationsToSceneHumanoids();
        }

        private void AttachAmbientAnimationsToSceneHumanoids()
        {
            _ambientHumanoidAnimators.Clear();
            var allAnimators = FindObjectsByType<Animator>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
            int idx = 0;
            for (int i = 0; i < allAnimators.Length; i++)
            {
                var a = allAnimators[i];
                if (a == null || a.avatar == null || !a.avatar.isHuman) continue;
                GameObject go = a.gameObject;
                if (go.GetComponentInParent<MeditationPoseDriver>() != null) continue; // Valerius meditando: pose própria
                var kneelPose = go.GetComponentInParent<KneelingBladePoseDriver>();
                if (kneelPose != null && kneelPose.IsReady) continue; // Valerius ajoelhado com a espada: pose própria
                if (_heroActor != null && (go.transform == _heroActor || go.transform.IsChildOf(_heroActor))) continue;
                if (_partnerActor != null && (go.transform == _partnerActor || go.transform.IsChildOf(_partnerActor))) continue;
                if (_extraAllyActor != null && (go.transform == _extraAllyActor || go.transform.IsChildOf(_extraAllyActor))) continue;

                string n = go.name.ToLowerInvariant();
                HeroMotionState state;
                string profileId = null;
                bool combatStance = false;

                if (n.Contains("valeriuskorr"))
                {
                    state = HeroMotionState.IdleOrStop;
                    profileId = "grao_arquiteto_lamina";
                    combatStance = false;
                }
                else if (n.Contains("dwarf"))
                {
                    state = HeroMotionState.IdleOrStop;
                    profileId = "npc_koor_dwarf_merchant";
                }
                else if (n.Contains("scavenger"))
                {
                    state = HeroMotionState.IdleOrStop;
                    profileId = "koor_scavenger";
                }
                else if (n.Contains("miner"))
                {
                    state = HeroMotionState.IdleOrStop;
                }
                else if (n.Contains("colosso") || n.Contains("stone_monster"))
                {
                    state = HeroMotionState.MonsterIdle2;
                    combatStance = true;
                }
                else if (n.Contains("scout"))
                {
                    state = HeroMotionState.SoldierIdle;
                    combatStance = false;
                }
                else
                {
                    state = HeroMotionState.IdleOrStop;
                }

                // Os FBX de Khar-Dûn referenciam "<asset>_albedo.png" sem caminho; a busca do importador (RecursiveUp a partir de
                // Models/KharDun) não acha Resources/Textures/KharDun/, então o material embutido do FBX fica branco.
                // Se o override da cena não vingou, aplica o material/texturas PBR AAA (inclui minerador e sucateiro de Koor!).
                if (n.Contains("scout") || n.Contains("colosso") || n.Contains("monster") || n.Contains("dwarf") ||
                    n.Contains("miner") || n.Contains("scavenger") || n.Contains("npc_koor"))
                {
                    string assetName = go.name.Replace("(Clone)", string.Empty).Trim();
                    int socketIdx = assetName.IndexOf("_Socket_", StringComparison.OrdinalIgnoreCase);
                    if (socketIdx > 0) assetName = assetName.Substring(0, socketIdx);
                    KharDunMonsterVisuals.ApplyKharDunMonsterTexturesIfUntextured(go, $"Models/KharDun/{assetName}");
                    // Remove LODGroup estático quebrado (herdava renderer nulo após conversão para SkinnedMeshRenderer)
                    var staleLod = go.GetComponent<LODGroup>();
                    if (staleLod != null) Destroy(staleLod);
                    foreach (var smr in go.GetComponentsInChildren<SkinnedMeshRenderer>(true))
                        if (smr != null) smr.updateWhenOffscreen = true;
                }

                float phase = 0.25f + (idx % 7) * 0.43f;
                var ctrl = HeroRuntimeSpawnAndLocomotion.AttachAmbientHumanoidAnimation(go, state, phase, combatStance, profileId);
                if (n.Contains("valeriuskorr"))
                    ValeriusKnightIntroDirector.EquipValeriusLavaBlade(go.transform);
                if (n.Contains("dwarf"))
                {
                    if (_cenarioCDwarfActor == null || n.Contains("npc_koor_dwarf_merchant"))
                        _cenarioCDwarfActor = go.transform;
                    var livingDwarf = go.GetComponent<DwarfBlacksmithLivingController>() ?? go.AddComponent<DwarfBlacksmithLivingController>();
                    livingDwarf.Configure(heroTarget: _heroActor, isInMotherShip: false);
                }
                if (ctrl != null)
                {
                    // NPC (minerador, sucateiro, anão, Valerius): pose parada com o tronco no rumo; monstro não.
                    bool isNpc = !(n.Contains("scout") || n.Contains("colosso") || n.Contains("stone_monster") || n.Contains("monster"));
                    ctrl.StanceYawCorrectionNpcOptIn = isNpc;
                    if (isNpc) RegisterWorldNpcActor(go.transform);
                    _ambientHumanoidAnimators.Add(ctrl);
                    idx++;
                }
            }
        }

        private void SyncSceneVisualsWithProgress()
        {
            if (Session?.Chapter01Trilogy == null) return;
            var prog = Session.Chapter01Trilogy;
            if (HiddenPortalStrongLight != null)
                HiddenPortalStrongLight.SetActive(prog.CenarioBHiddenPortalActive);

            if (SceneKind == KharDunSceneKind.CenarioA_CrateraDaNave)
            {
                bool caveUnlocked = prog.CenarioBCaveUnlocked
                    || prog.ValeriusKorrRecruited
                    || prog.IsPartyMember(PartyCompanionIds.ValeriusKorr);
                bool needsLeap = prog.NeedsValeriusLeapOfFaith && !IsPendingReturnToCrashedShip;
                _leapOfFaith?.Perch?.SetMissionHighlight(needsLeap);
                if (_caveEntranceNeonGlow == null) EnsureCaveEntranceNeonGlow();
                _caveEntranceNeonGlow?.SetUnlockedBoost(caveUnlocked && !needsLeap && !IsPendingReturnToCrashedShip);
                EnsureCenarioAReturnDwarfByCrashedShip();
            }

            if (SceneKind == KharDunSceneKind.CenarioB_CavernaDos4Pilares)
            {
                bool bridgeUp = prog.CenarioBCrystalBridgeMaterialized || prog.CenarioBPillarPuzzleSolved || IsPendingReturnToCrashedShip;
                if (bridgeUp && !prog.CenarioBCrystalBridgeMaterialized)
                    prog.CenarioBCrystalBridgeMaterialized = true;
                SyncCenarioBCrystalBridgeVisibility(bridgeUp);
                SyncCenarioBFloatingCrystalVisibility(prog.CenarioBFloatingCrystalCollected);
                SyncCenarioBHiddenDoorAndAura(prog.CenarioBHiddenPortalActive, snapIfAlreadyOpen: false);
                _pillarPuzzle?.SyncFromSaveIfIdle();
                if (_cenarioBReturnStairsGlow == null)
                {
                    Transform stairsSock = FindSocket("Socket_EntryStairs_CenarioB");
                    if (stairsSock != null)
                    {
                        Vector3 exitOutward = ResolveOutwardDirectionFromPortal(stairsSock);
                        _cenarioBReturnStairsGlow = CaveEntranceNeonGlowController.EnsureDaylightCaveExit(stairsSock, exitOutward);
                    }
                }
            }

            if (SceneKind == KharDunSceneKind.CenarioC_CidadeDoKoorEColosso)
            {
                SyncCenarioCOpenCaveDoorsAura();
                var d = Session?.CenarioCBossDilemma;
                bool beforeBoss = d == null || d.Phase == CenarioCBossSequencePhase.NotEntered;
                if (beforeBoss && !prog.Phase1Completed)
                {
                    prog.ActiveMap = Chapter01MapId.Map3_KharDunCenarioC;
                    prog.ActiveObjectiveText = prog.KoorDwarfShopTutorialCompleted
                        ? Chapter01TrilogyProgressState.CenarioCBossObjectiveText
                        : Chapter01TrilogyProgressState.CenarioCTalkToDwarfObjectiveText;
                }
            }

            if (_objectiveText != null)
                _objectiveText.text = prog.ActiveObjectiveText;

            SyncDroppedSuperChestsNow(playSkyDrop: false);
        }

        /// <summary>
        /// Sincroniza imediatamente em 3D todos os Super Baús dinâmicos dropados em Khar-Dûn
        /// (Chefe 100% / General 1%), pousando-os na cota real do piso 3D com queda do céu + feixe dourado.
        /// </summary>
        public void SyncDroppedSuperChestsNow(bool playSkyDrop = false)
        {
            if (_sceneChestController == null)
            {
                _sceneChestController = gameObject.GetComponent<TreasureChestWorldController>()
                    ?? gameObject.AddComponent<TreasureChestWorldController>();
                _sceneChestController.EnsureRoot(transform);
            }
            _sceneChestController.SyncWithSession(
                Session,
                visible: true,
                planetIdOverride: "planet_khardun",
                includeStaticPlanetChests: false,
                groundYSampler: SampleChestGroundY,
                playSkyDropOnNewDynamic: playSkyDrop);
        }

        private float SampleChestGroundY(Vector3 worldPos, float fallbackY)
        {
            float baseY = fallbackY;
            if (IsWorldPointWalkable(worldPos, out float gridY))
                baseY = gridY;
            else if (_heroActor != null)
                baseY = _currentHeroGroundY;
            return TreasureChestModelFit.SampleChestFloorY(
                new Vector3(worldPos.x, baseY, worldPos.z),
                baseY,
                _heroActor,
                _partnerActor);
        }

        /// <summary>
        /// Busca GameObject por nome na cena INCLUINDO objetos desativados (<c>GameObject.Find</c> ignora inativos
        /// e fazia a Ponte de Cristal nunca mais reaparecer depois de ser ocultada no Start do Cenário B!).
        /// </summary>
        private GameObject FindSceneObjectIncludingInactive(string objectName)
        {
            if (string.IsNullOrEmpty(objectName)) return null;
            var activeHit = GameObject.Find(objectName);
            if (activeHit != null) return activeHit;

            var scene = gameObject.scene.IsValid() ? gameObject.scene : SceneManager.GetActiveScene();
            if (!scene.IsValid() || !scene.isLoaded) return null;

            var roots = scene.GetRootGameObjects();
            for (int r = 0; r < roots.Length; r++)
            {
                var root = roots[r];
                if (root == null) continue;
                var all = root.GetComponentsInChildren<Transform>(includeInactive: true);
                for (int i = 0; i < all.Length; i++)
                {
                    if (all[i] != null && string.Equals(all[i].name, objectName, StringComparison.Ordinal))
                        return all[i].gameObject;
                }
            }
            return null;
        }

        /// <summary>
        /// Materializa ou oculta a Ponte de Cristal do Cenário B mantendo referência em cache (nunca depende de GameObject.Find em objeto inativo),
        /// sincronizando luzes, renderers, colisor do tabuleiro e malha de navegação A*.
        /// </summary>
        public void SyncCenarioBCrystalBridgeVisibility(bool materialized)
        {
            if (_crystalBridgeObject == null)
                _crystalBridgeObject = FindSceneObjectIncludingInactive("cavern_crystal_bridge");

            if (_crystalBridgeObject == null && materialized)
            {
                // Fallback de segurança caso a cena não contenha o FBX assado da ponte
                float deckWalkY = _gridB != null ? _gridB.GetWorldYAt(30, 15) : 0.45f;
                Vector3 center = new Vector3(
                    KharDunCenarioBGridData.GridToWorldX(30.0f),
                    deckWalkY,
                    KharDunCenarioBGridData.GridToWorldZ(15.5f));

                var prefab = Resources.Load<GameObject>("Models/KharDun/cavern_crystal_bridge");
                if (prefab != null)
                {
                    _crystalBridgeObject = Instantiate(prefab, center, Quaternion.Euler(0f, 270f, 0f));
                    _crystalBridgeObject.name = "cavern_crystal_bridge";
                    _crystalBridgeObject.transform.localScale = new Vector3(1.22f, 0.72f, 1.08f);
                    AAAVisualMaterialUpgrader.UpgradeInstantiatedModel(_crystalBridgeObject, "cavern_crystal_bridge");
                    var renderers = _crystalBridgeObject.GetComponentsInChildren<Renderer>(true);
                    if (renderers.Length > 0)
                    {
                        Bounds b = renderers[0].bounds;
                        for (int i = 1; i < renderers.Length; i++) b.Encapsulate(renderers[i].bounds);
                        float deckSurfaceY = b.max.y - 0.14f;
                        _crystalBridgeObject.transform.position += new Vector3(0f, deckWalkY - deckSurfaceY, 0f);
                    }
                }
                else
                {
                    _crystalBridgeObject = GameObject.CreatePrimitive(PrimitiveType.Cube);
                    _crystalBridgeObject.name = "cavern_crystal_bridge";
                    _crystalBridgeObject.transform.position = new Vector3(center.x, deckWalkY - 0.14f, center.z);
                    _crystalBridgeObject.transform.localScale = new Vector3(8.6f, 0.28f, 5.2f);
                    var r = _crystalBridgeObject.GetComponent<Renderer>();
                    if (r != null)
                    {
                        var shader = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
                        var mat = new Material(shader) { color = new Color(0.24f, 0.96f, 0.80f, 1f) };
                        mat.EnableKeyword("_EMISSION");
                        mat.SetColor("_EmissionColor", new Color(0.24f, 0.96f, 0.80f) * 1.35f);
                        r.sharedMaterial = mat;
                    }
                }

                if (_crystalBridgeObject.transform.Find("BridgeWalkableDeckCollider") == null)
                {
                    var deckColGo = new GameObject("BridgeWalkableDeckCollider");
                    deckColGo.transform.SetParent(_crystalBridgeObject.transform, false);
                    deckColGo.transform.position = new Vector3(center.x, deckWalkY - 0.15f, center.z);
                    deckColGo.transform.rotation = Quaternion.identity;
                    var box = deckColGo.AddComponent<BoxCollider>();
                    box.size = new Vector3(8.6f, 0.30f, 5.2f);
                }
            }

            if (_crystalBridgeObject != null)
            {
                if (_crystalBridgeObject.activeSelf != materialized)
                    _crystalBridgeObject.SetActive(materialized);
                if (materialized)
                {
                    foreach (var rend in _crystalBridgeObject.GetComponentsInChildren<Renderer>(true))
                        if (rend != null) rend.enabled = true;
                    foreach (var col in _crystalBridgeObject.GetComponentsInChildren<Collider>(true))
                        if (col != null) col.enabled = true;
                }
            }

            if (!_crystalBridgeLightsCached)
            {
                _crystalBridgeLightsCached = true;
                _crystalBridgeLights.Clear();
                string[] lightNames = { "Light_CrystalBridge_Center", "Light_CrystalBridge_EastHead", "Light_CrystalBridge_WestHead" };
                for (int i = 0; i < lightNames.Length; i++)
                {
                    var lgo = FindSceneObjectIncludingInactive(lightNames[i]);
                    if (lgo != null) _crystalBridgeLights.Add(lgo);
                }
            }

            for (int i = 0; i < _crystalBridgeLights.Count; i++)
            {
                if (_crystalBridgeLights[i] != null)
                    _crystalBridgeLights[i].SetActive(materialized);
            }

            if (materialized != _lastCrystalBridgeMaterialized)
            {
                _lastCrystalBridgeMaterialized = materialized;
                Physics.SyncTransforms();
                if (_nav != null)
                    RefreshPropNavigationBlocks();
            }
        }

        private void PreArmNearbyCheckpointsInRange(Vector3 heroPos)
        {
            var socketsRoot = GameObject.Find("06_Gameplay_Sockets_And_Triggers") ?? GameObject.Find("05_Gameplay_Sockets_And_Triggers");
            if (socketsRoot == null) return;
            foreach (Transform child in socketsRoot.transform)
            {
                if (child == null || !child.name.StartsWith("Socket_Checkpoint_", StringComparison.Ordinal)) continue;
                float distCp = Vector2.Distance(
                    new Vector2(heroPos.x, heroPos.z),
                    new Vector2(child.position.x, child.position.z));
                if (distCp < CheckpointRearmRadiusMeters)
                    _autoSavedCheckpointsInRange.Add(child.name);
            }
        }

        private const string ModalGateOwner = "khardun-scene-modals";

        private void OnEnable()
        {
            MigrateLegacyCameraPreset();
            SplitCharacterModalPanel.OnUnitEquipmentChanged += OnModalUnitEquipmentChanged;
            LevelUpCelestialVfxController.RegisterTargetResolver(ResolveLevelUpTarget);
            // Item removido fora da ficha (rewind da morte, troca de set...) também some do modelo 3D.
            EquipmentVisualSyncWatcher.Attach(gameObject,
                () => Session != null && Session.PlayerSquad != null && Session.PlayerSquad.Count > 0 ? Session.PlayerSquad[0] : null,
                OnModalUnitEquipmentChanged);
        }

        private void OnDisable()
        {
            if (Session != null && Session.LiveWorldPoseSync == SyncLiveHeroPoseToSession)
                Session.LiveWorldPoseSync = null;
            SplitCharacterModalPanel.OnUnitEquipmentChanged -= OnModalUnitEquipmentChanged;
            LevelUpCelestialVfxController.UnregisterTargetResolver(ResolveLevelUpTarget);
            // Cena saindo com modal aberto não pode deixar o portão estático fechado para a próxima cena.
            UIInputBlocker.SetModalOpen(ModalGateOwner, false);
            UIInputBlocker.SetSoftMenuOpen(SoftMenuGateOwner, false);
            _smartOccluderFader.RestoreAll();
            UnregisterPreloadSource();
            _dwarfEvacuationDialogueRunning = false;
            CavernCollapseRocks?.SetPaused(false);
            IsAnyToastVisible = false;
            var evacDilemma = Session?.CenarioCBossDilemma;
            if (SceneKind == KharDunSceneKind.CenarioC_CidadeDoKoorEColosso
                && evacDilemma != null && evacDilemma.EvacuationCountdownActive && !evacDilemma.BacktrackEscapeCompleted
                && SlowMoDilemmaOverlay != null && SlowMoDilemmaOverlay.isActiveAndEnabled)
            {
                SlowMoDilemmaOverlay.UpdateEvacuationCountdownHud(
                    true, evacDilemma.RemainingEvacuationSeconds, awaitingDwarfTalk: evacDilemma.AwaitingDwarfEvacuationTalk, paused: false);
            }
        }

        private void OnDestroy()
        {
            _dwarfEvacuationDialogueRunning = false;
            CavernCollapseRocks?.SetPaused(false);
            IsAnyToastVisible = false;
        }

        private bool ResolveLevelUpTarget(CombatUnitState unit, out Transform target, out float footOffsetY)
        {
            target = null;
            footOffsetY = 0f;
            if (unit == null || Session == null || Session.PlayerSquad == null) return false;
            EnsurePartyBodyUnits();
            if (BodyIsUnit(_heroActor, unit) || (_partyBodyUnits.Count == 0 && Session.PlayerSquad.Count > 0 && _heroActor != null && IsSameUnit(Session.PlayerSquad[0], unit)))
            {
                target = _heroActor;
                footOffsetY = _heroFootOffsetY;
                return true;
            }
            if (BodyIsUnit(_partnerActor, unit))
            {
                target = _partnerActor;
                footOffsetY = _partnerFootOffsetY;
                return true;
            }
            if (BodyIsUnit(_extraAllyActor, unit))
            {
                target = _extraAllyActor;
                footOffsetY = _extraAllyFootOffsetY;
                return true;
            }
            if (_partnerActor != null && _partyBodyUnits.Count == 0 && !string.IsNullOrEmpty(unit.UnitId)
                && (unit.UnitId.IndexOf("valerius", StringComparison.OrdinalIgnoreCase) >= 0
                    || (Session.PlayerSquad.Count > 1 && IsSameUnit(Session.PlayerSquad[1], unit))))
            {
                target = _partnerActor;
                footOffsetY = _partnerFootOffsetY;
                return true;
            }
            if (_extraAllyActor != null && _partyBodyUnits.Count == 0 && GameSession.IsPermanentProtagonistCompanion(unit))
            {
                target = _extraAllyActor;
                footOffsetY = _extraAllyFootOffsetY;
                return true;
            }
            return false;
        }

        public void RefreshHeroWeaponVisuals()
        {
            if (Session == null || Session.PlayerSquad == null || Session.PlayerSquad.Count == 0) return;
            OnModalUnitEquipmentChanged(Session.PlayerSquad[0]);
        }

        private void OnModalUnitEquipmentChanged(CombatUnitState unit)
        {
            Session?.SyncSquadWeaponMasteryBonuses();
            if (unit == null || Session == null || Session.PlayerSquad == null || Session.PlayerSquad.Count == 0)
                return;
            EnsurePartyBodyUnits();

            bool isHeroBody = _heroActor != null && (BodyIsUnit(_heroActor, unit)
                || (_partyBodyUnits.Count == 0 && IsSameUnit(Session.PlayerSquad[0], unit)));
            bool isPartnerBody = !isHeroBody && _partnerActor != null && BodyIsUnit(_partnerActor, unit);
            bool isExtraBody = !isHeroBody && !isPartnerBody && _extraAllyActor != null && BodyIsUnit(_extraAllyActor, unit);
            if (!isHeroBody && !isPartnerBody && !isExtraBody)
                return;

            Transform targetActor = isHeroBody ? _heroActor : (isPartnerBody ? _partnerActor : _extraAllyActor);
            HeroAnimationController targetAnim = isHeroBody ? _heroAnim : (isPartnerBody ? _partnerAnim : _extraAllyAnim);
            CharacterWeaponAttachmentController targetWeapon = isHeroBody ? _heroWeapon : (isPartnerBody ? _partnerWeapon : ExtraAllyWeapon);

            if (targetActor != null && targetActor.GetComponent<PlanetDiscover.Presentation.Characters.ModularAvatarEquipmentAssembler>() != null)
            {
                HeroRuntimeSpawnAndLocomotion.SyncModularAvatarEquipment(targetActor.gameObject, unit, ResolveBodyAvatar(unit));
            }
            if (targetWeapon != null)
            {
                string profileId = ResolveProfileIdForPartyBody(unit, targetWeapon.ActiveProfileId);
                targetWeapon.ApplyLoadoutForUnit(unit, profileId, Session.WeaponEnchants);
            }
            if (isHeroBody)
            {
                if (_heroActor != null && _heroJumpOffsetY <= 0.02f
                    && !IsHeroMountedOnFrontier
                    && (_heroAnim == null || !_heroAnim.IsMountedPoseActive))
                {
                    _heroFootOffsetY = HeroRuntimeSpawnAndLocomotion.RefineFootOffsetForCurrentPose(
                        _heroActor, _heroAnim, _heroFootOffsetY, _currentHeroGroundY, 0f);
                }
                GetComponent<EquipmentVisualSyncWatcher>()?.MarkSynced(unit);
                UpdatePetCompanion(0f);
            }
            else if (isPartnerBody && _partnerActor != null)
            {
                _partnerFootOffsetY = HeroRuntimeSpawnAndLocomotion.RefineFootOffsetForCurrentPose(
                    _partnerActor, targetAnim, _partnerFootOffsetY, _partnerActor.position.y - _partnerFootOffsetY, 0f);
            }
            else if (isExtraBody && _extraAllyActor != null)
            {
                _extraAllyFootOffsetY = HeroRuntimeSpawnAndLocomotion.RefineFootOffsetForCurrentPose(
                    _extraAllyActor, targetAnim, _extraAllyFootOffsetY, _extraAllyActor.position.y - _extraAllyFootOffsetY, 0f);
            }
        }

        /// <summary>Liga a inicialização fatiada no Start (padrão). Desligado = caminho síncrono antigo.</summary>
        public static bool SliceInitUnderLoading = true;
        private float _nextActorVisibilityAuditTime;
        private float _timedActionCommitElapsed;
        private float _nextUnstickWarnTime;
        private float _nextStatusMultWarnTime;
        private float _blockedMoveContinuousSeconds;
        private float _nextBlockedMoveDiagTime;

        private void Update()
        {
            if (!_runtimeReady) return; // inicialização fatiada ainda rodando sob o loading
            EnsurePreloadRegistration();
            SyncCompanionBodyLifeStates(instantToDead: false);
            if (Time.unscaledTime >= _nextActorVisibilityAuditTime)
            {
                _nextActorVisibilityAuditTime = Time.unscaledTime + 1.5f;
                if (_heroActor != null) HeroRuntimeSpawnAndLocomotion.AuditAndHealActorRenderers(_heroActor, "KharDunHeroRuntime");
                if (_partnerActor != null) HeroRuntimeSpawnAndLocomotion.AuditAndHealActorRenderers(_partnerActor, "KharDunPartnerRuntime");
                if (_extraAllyActor != null) HeroRuntimeSpawnAndLocomotion.AuditAndHealActorRenderers(_extraAllyActor, "KharDunExtraRuntime");
            }
            if (_toastTimer > 0f)
            {
                float toastDt = Time.unscaledDeltaTime;
                _toastTimer -= toastDt;
                if (_toastTimer <= 0f)
                {
                    IsAnyToastVisible = false;
                    if (_toastText != null) _toastText.text = "";
                    if (_toastCanvasGroup != null) _toastCanvasGroup.alpha = 0f;
                    var rootGo = _toastRootGo != null
                        ? _toastRootGo
                        : (_toastText != null && _toastText.transform.parent != null && _toastText.transform.parent.parent != null
                            ? _toastText.transform.parent.parent.gameObject
                            : null);
                    if (rootGo != null) rootGo.SetActive(false);
                }
                else
                {
                    UpdateToastTopOffset();
                    _toastFade = Mathf.Min(1f, _toastFade + toastDt / 0.18f);
                    float outFade = _toastTimer < 0.45f ? Mathf.Clamp01(_toastTimer / 0.45f) : 1f;
                    float alpha = _toastFade * outFade;
                    if (_toastCanvasGroup != null) _toastCanvasGroup.alpha = alpha * 0.96f;
                }
            }

            bool cutsceneOrSlowMo =
                (CutsceneVideoOverlay != null && CutsceneVideoOverlay.IsPlaying) ||
                (SlowMoDilemmaOverlay != null && SlowMoDilemmaOverlay.IsActive);

            // Atalhos de interface mesmo com a ficha/diário abertos (não durante cutscene).
            // Com diálogo/modal/painel da party aberto o roteador fica quieto: Esc/Enter/Y são deles
            // (senão o Esc que fecha o painel da IA também abriria as configurações).
            // Tutoriais visíveis (jogabilidade ou party): Esc pula o tutorial quando não há outro menu aberto
            // para fechar primeiro, e não deixa o mesmo Esc abrir Configurações.
            bool cancelPressed = GameInputBindings.WasPressed(GameInputAction.Cancel);
            bool tutorialOwnsInput = _tutorial != null && _tutorial.Flow != null && _tutorial.Flow.IsAwaitingSkipConfirm;
            bool tutorialEatsEsc = _tutorial != null && _tutorial.ConsumesEscape && cancelPressed;
            bool aiPanelClosedThisFrame = _party != null && _party.AiPanel != null && _party.AiPanel.ClosedOnFrame == Time.frameCount;
            bool partyTutorialActiveOrClosedThisFrame = _party != null && _party.TutorialOverlay != null
                && (_party.TutorialOverlay.IsOpen || _party.TutorialOverlay.ClosedOnFrame == Time.frameCount);
            bool anyNonPartyModalBeforePoll = IsAnyNonPartyModalOpen;
            bool partyTutorialEatsEsc = cancelPressed && partyTutorialActiveOrClosedThisFrame && !anyNonPartyModalBeforePoll;
            if (cancelPressed && anyNonPartyModalBeforePoll && _party != null && _party.TutorialOverlay != null)
                _party.TutorialOverlay.SuppressCancelThisFrame();

            if (!cutsceneOrSlowMo && !PartyUiInputGate.IsBlocking && !aiPanelClosedThisFrame && !tutorialOwnsInput && !tutorialEatsEsc && !partyTutorialEatsEsc)
            {
                GameplayShortcutRouter.Poll(BuildShortcutHost());
                var gui = GetComponent<GameplayUiRuntime>();
                if (_tutorial != null && _tutorial.IsVisible && gui != null && gui.CharacterModal != null && gui.CharacterModal.IsOpen)
                    _tutorial.Notify(GameplayTutorialAction.OpenInventoryOrCharacter);
            }

            // Menus NÃO pausam o mundo (t536u): loja, inventário, ficha, mapa, bestiário, baú, saves e configurações
            // só travam o input do herói; monstros, combate, status e spawns seguem. Só cutscene/vídeo, loading,
            // tutorial bloqueante e eventos roteirizados congelam (MenuWorldRules / Game/Docs/NO_PAUSE_MENUS.md).
            var menuWorld = UpdateMenuWorldGate(tutorialOwnsInput);
            if (menuWorld.AnyMenuOpen || !MenuWorldRules.ShouldTickWorld(menuWorld)) _worldCombat?.ExitEngagedCombat(); // menu/diálogo/cutscene encerra o combate engajado

            bool balloonActive = _balloonDialogue != null && _balloonDialogue.IsActive;
            if (_dwarfEvacuationDialogueRunning && !balloonActive)
            {
                _dwarfEvacuationDialogueRunning = false;
                EnsureCavernCollapseRocksController()?.SetPaused(false);
                var evacDilemma = Session?.CenarioCBossDilemma;
                if (SceneKind == KharDunSceneKind.CenarioC_CidadeDoKoorEColosso
                    && evacDilemma != null && evacDilemma.EvacuationCountdownActive && !evacDilemma.BacktrackEscapeCompleted)
                {
                    SlowMoDilemmaOverlay?.UpdateEvacuationCountdownHud(
                        true, evacDilemma.RemainingEvacuationSeconds, awaitingDwarfTalk: evacDilemma.AwaitingDwarfEvacuationTalk, paused: false);
                }
            }
            else if (!_dwarfEvacuationDialogueRunning && !balloonActive && CavernCollapseRocks != null && CavernCollapseRocks.IsPaused)
            {
                CavernCollapseRocks.SetPaused(false);
            }

            if (!MenuWorldRules.ShouldTickWorld(menuWorld))
            {
                _worldCombat?.HideAllOverheadBars();
                if (_dwarfEvacuationDialogueRunning || balloonActive)
                {
                    if (CavernCollapseRocks != null && !CavernCollapseRocks.IsPaused)
                        CavernCollapseRocks.SetPaused(true);
                    var evacDilemma = Session?.CenarioCBossDilemma;
                    if (_dwarfEvacuationDialogueRunning && SceneKind == KharDunSceneKind.CenarioC_CidadeDoKoorEColosso
                        && evacDilemma != null && evacDilemma.EvacuationCountdownActive && !evacDilemma.BacktrackEscapeCompleted)
                    {
                        SlowMoDilemmaOverlay?.UpdateEvacuationCountdownHud(
                            true, evacDilemma.RemainingEvacuationSeconds, awaitingDwarfTalk: evacDilemma.AwaitingDwarfEvacuationTalk, paused: true);
                    }
                }
                if (_heroAnim != null)
                    HeroRuntimeSpawnAndLocomotion.DriveExplorationAnimation(_heroAnim, Vector3.zero, _currentHeroGroundY, Time.unscaledDeltaTime, false, HeroMoveSpeed);
                return;
            }

            // Não anula o hit-stop do HD2DCameraRig nem a câmera lenta do Salto da Fé (eles mesmos devolvem a escala ao terminar).
            bool leapActive = _leapOfFaith != null && _leapOfFaith.IsLeaping;
            if (Time.timeScale < 0.99f && !HD2DCameraRig.IsGlobalHitStopActive && !leapActive)
                Time.timeScale = 1f;

            if (leapActive)
            {
                _leapOfFaith.TickLeap(Time.unscaledDeltaTime);
                _worldPrompt.Hide(Time.unscaledDeltaTime);
                UpdateSceneBgm(Time.unscaledDeltaTime);
                return;
            }

            float dt = Mathf.Clamp(Time.deltaTime, 0f, 0.05f);
            if (float.IsNaN(HeroInputLockSeconds) || float.IsInfinity(HeroInputLockSeconds))
                HeroInputLockSeconds = 0f;
            else if (HeroInputLockSeconds > 8f && !cutsceneOrSlowMo)
                HeroInputLockSeconds = 8f;
            if (HeroInputLockSeconds > 0f) HeroInputLockSeconds = Mathf.Max(0f, HeroInputLockSeconds - dt);
            if (!UIInputBlocker.AreGameplayKeysBlocked && DesktopInputRouter.WasSwitchPartyLeaderPressed())
            {
                TrySwitchToNextPartyMember();
            }
            bool chestClicked = HandleMouseChestClick();
            _worldCombat?.HandlePointer(chestClicked);
            UpdateHeroAndCamera(dt, menuWorld.AnyMenuOpen);
            TickCameraSpiritVfx(Time.unscaledDeltaTime);
            TickHiddenCaveDoorAnimation(dt);
            TickCenarioCCavernCollapseSequence(dt);
            TickKharDunCosmicTimeAndSurvival(dt, cutsceneOrSlowMo || menuWorld.AnyMenuOpen);
            TickReturnJourneyProximity();
            TickCaveEntranceProximity(dt, menuWorld.AnyMenuOpen);
            UpdatePetCompanion(dt);
            WorldLootDropManager.FindForScene(gameObject.scene)?.TickSobAutoMagnet(CameraFocusPoint, HeroTransform, Session, ShowToast);
            ScanNearestInteractable();
            if (!menuWorld.AnyMenuOpen && TickValeriusIntroTrigger()) return; // cutscene não começa com menu aberto
            _worldCombat?.Tick(dt); // IA, combate, spawns e status seguem com menu aberto
            UpdateSceneBgm(Time.unscaledDeltaTime);

            bool hadInteractable = !string.IsNullOrEmpty(_nearestInteractableName);
            // A tecla que acabou de fechar um modal (Enter/F/A) não reabre o baú/NPC do lado.
            // Espaço e skills não entram nesta trava: só AreGameplayKeysBlocked (clique na UI).
            bool interacted = !UIInputBlocker.AreConfirmKeysBlocked && DesktopInputRouter.WasInteractOrConfirmPressed();
            if (interacted)
            {
                // [F] perto do aliado preso nas raízes: corta (antes de baú/NPC)
                if (_worldCombat == null || !_worldCombat.TryCutAllyRoots()) TryInteractNearest();
            }

            TickGameplayTutorial(interacted && hadInteractable);
        }

        public GameplayShortcutHost BuildShortcutHost()
        {
            var ui = GameplayUiRuntime.Ensure(gameObject, Session);
            string objective = _objectiveText != null ? _objectiveText.text : "";
            var host = ui.BuildHost(
                Session,
                objective,
                toggleMap: () => _railMinimap?.ToggleExpanded(),
                quickSave: () => OpenSaveSlotsPanel($"{SceneKind} · Save Rápido"),
                cycleMinimap: CycleRightRailMinimap,
                tryCloseLegacy: () =>
                {
                    if (_railMinimap != null && _railMinimap.CloseExpandedIfOpen())
                        return true;
                    if (_saveSlotsPanel != null && _saveSlotsPanel.IsVisibleOrClosing)
                    {
                        _saveSlotsPanel.Close();
                        return true;
                    }
                    if (_chestLootModal != null && _chestLootModal.IsVisibleOrClosing)
                    {
                        // Fecha/avança o modal do baú via Esc e sempre consome a tecla (inclusive durante o fade de saída) para não abrir configurações.
                        _chestLootModal.TryHandleEscape();
                        return true;
                    }
                    if (_dwarfShopPanel != null && _dwarfShopPanel.IsVisibleOrClosing)
                        return true;
                    return false;
                });
            if (_party != null)
                host.TogglePartyAi = () =>
                {
                    if (_party.IsValeriusInParty) _party.ToggleAiPanel();
                    else ShowToast("Nenhum parceiro no grupo ainda.");
                };
            return host;
        }

        /// <summary>Painel em tela cheia cobrindo o mundo (ficha/inventário/diário/bestiário, loja, saves, baú): a aura de combate aparece.</summary>
        public bool IsFullScreenPanelOpen
        {
            get
            {
                var gameplayUi = GetComponent<GameplayUiRuntime>();
                return (gameplayUi != null && gameplayUi.IsGameplayMenuOpen()) ||
                       (_dwarfShopPanel != null && _dwarfShopPanel.IsVisibleOrClosing) ||
                       (_saveSlotsPanel != null && _saveSlotsPanel.IsVisibleOrClosing) ||
                       (_chestLootModal != null && _chestLootModal.IsVisibleOrClosing);
            }
        }

        /// <summary>Algum modal do mapa (vídeo, dilema, loja, saves, baú) que não é da party está aberto.</summary>
        public bool IsAnyNonPartyModalOpen
        {
            get
            {
                var gameplayUi = GetComponent<GameplayUiRuntime>();
                return MapTransitionLoadingController.IsAnyTransitioning ||
                       (CutsceneVideoOverlay != null && CutsceneVideoOverlay.IsPlaying) ||
                       (SlowMoDilemmaOverlay != null && SlowMoDilemmaOverlay.IsActive) ||
                       (_dwarfShopPanel != null && _dwarfShopPanel.IsVisibleOrClosing) ||
                       (_saveSlotsPanel != null && _saveSlotsPanel.IsVisibleOrClosing) ||
                       (_chestLootModal != null && _chestLootModal.IsVisibleOrClosing) || // fechando ainda segura o input
                       (_balloonDialogue != null && _balloonDialogue.IsActive) ||          // balões (só sem party: ver abaixo)
                       (_pillarPuzzle != null && _pillarPuzzle.IsBlockingInput) ||         // modal do Enigma dos 4 Pilares
                       (gameplayUi != null && gameplayUi.IsBlockingWorld()) ||            // ficha/diário/bestiário (I, C, J…)
                       HudShortcutsMenu.IsAnyBlockingInput ||                             // menu Atalhos
                       (_knightIntro != null && _knightIntro.IsBlockingInput);            // fade/encenação do encontro com Valerius
            }
        }

        /// <summary>
        /// Executa um passo determinístico de locomoção padrão (útil para testes automatizados e verificação GPU).
        /// </summary>
        public bool SimulateMovementStep(Vector2 moveInput, float dt, bool sprint = false)
        {
            if (dt <= 0f) return false;
            bool moved = ApplyMovementStep(moveInput, dt, sprint);
            if (!Application.isPlaying && _heroAnim != null)
            {
                _heroAnim.EvaluateGraphStepForBatch(dt);
                if (!IsHeroMountedOnFrontier && !_heroAnim.IsMountedPoseActive)
                {
                    _heroFootOffsetY = HeroRuntimeSpawnAndLocomotion.RefineFootOffsetForCurrentPose(
                        _heroActor, _heroAnim, _heroFootOffsetY, _currentHeroGroundY, dt);
                }
            }
            ApplyCameraTransform(immediate: false);
            return moved;
        }

        /// <param name="menuOpen">Menu aberto (o mundo roda): WASD/zoom/giro de câmera por teclado são ignorados;
        /// o caminho de clique/auto-approach em curso continua (auto-ataque segue o alvo).</param>
        private void UpdateHeroAndCamera(float dt, bool menuOpen = false)
        {
            // Rotação livre 360° (Q/E contínuo, Botão Direito/Meio/Ctrl + Mouse, Analógico Direito) + Zoom livre (1,6m..85m)
            if (!menuOpen)
            {
                if (GameInputBindings.IsHeld(GameInputAction.CameraLeft)) _targetYawDegrees -= 115f * dt;
                if (GameInputBindings.IsHeld(GameInputAction.CameraRight)) _targetYawDegrees += 115f * dt;
                // Resetar câmera: tecla (padrão Home) ou clique no analógico direito (R3).
                var padForCamReset = UnityEngine.InputSystem.Gamepad.current;
                if (GameInputBindings.WasPressed(GameInputAction.CameraReset)
                    || (padForCamReset != null && padForCamReset.rightStickButton.wasPressedThisFrame))
                    ResetCameraToDefault();
            }
            Vector2 rStick = menuOpen ? Vector2.zero : DesktopInputRouter.GetRightStickVector();
            if (Mathf.Abs(rStick.x) > 0.05f) _targetYawDegrees += rStick.x * 125f * dt;

            UpdateCameraOrbit(dt);

            float zoomDelta = menuOpen ? 0f : DesktopInputRouter.GetCameraZoomDelta(dt); // scroll é da lista do menu
            if (Mathf.Abs(zoomDelta) > 0.001f)
                CameraDistance = CameraOrbitRules.ApplyZoom(CameraDistance, zoomDelta, MinCameraDistance, MaxCameraDistance);

            Vector2 move = menuOpen ? Vector2.zero : DesktopInputRouter.GetMoveVector();
            bool isSprinting = !menuOpen && DesktopInputRouter.IsSprintHeld();
            // Shift/RT apertado em combate foi esquiva: segurar não vira corrida; só corre de novo soltando e apertando
            if (_sprintNeedsRelease)
            {
                if (!isSprinting) _sprintNeedsRelease = false;
                else isSprinting = false;
            }
            if (HeroInputLockSeconds > 0f)
            {
                move = Vector2.zero;
                isSprinting = false;
            }
            else if (_worldCombat != null && _worldCombat.IsHeroRooted)
            {
                // Enraizado (Raízes Sísmicas do 1º Boss): pés presos; ataques e skills continuam
                move = Vector2.zero;
                isSprinting = false;
                ClearClickMove();
            }
            else if (move.sqrMagnitude > 0.001f)
            {
                ClearClickMove(); // WASD cancela o caminho do clique
            }
            else if (IsClickMoving)
            {
                move = ComputeClickMoveInput();
            }
            // Golpe com tempo medido: até o início da recuperação o herói fica plantado (o caminho do clique
            // continua guardado); na recuperação, andar cancela o resto do golpe (Diablo IV).
            bool actionHold = false;
            var ha = HeroAnimator;
            if (ha != null && ha.IsTimedActionActive && ha.IsActionCommitted)
                _timedActionCommitElapsed += Mathf.Max(0f, dt);
            else
                _timedActionCommitElapsed = 0f;

            if (ha != null && ha.IsTimedActionActive && move.sqrMagnitude > 0.001f)
            {
                if (ha.IsActionCommitted && _timedActionCommitElapsed < 4.0f) { move = Vector2.zero; isSprinting = false; actionHold = true; }
                else if (!ha.IsActionCommitted) ha.CancelTimedAction(blendToIdle: false);
            }
            bool clickMoving = IsClickMoving;
            bool movedStep = ApplyMovementStep(move, dt, isSprinting);
            // Caminho do clique travado por um obstáculo físico (prop): desiste em vez de "patinar" no lugar
            if (clickMoving && IsClickMoving && !actionHold)
            {
                _clickStuckTimer = movedStep ? 0f : _clickStuckTimer + dt;
                if (_clickStuckTimer > 0.6f) { ClearClickMove(); _clickStuckTimer = 0f; }
            }

            ApplyCameraTransform(immediate: false);
        }

        private float ResolveSafeHeroStatusMoveMultiplier()
        {
            float m = HeroStatusMoveMultiplier;
            if (float.IsNaN(m) || float.IsInfinity(m))
            {
                HeroStatusMoveMultiplier = 1f;
                return 1f;
            }
            if (m < 0f)
            {
                m = 0f;
                HeroStatusMoveMultiplier = 0f;
            }
            if (m <= 0.01f)
            {
                bool heldByCombat = _worldCombat != null && (_worldCombat.IsHeroCastingActive || _worldCombat.IsHeroRooted);
                var heroUnit = Session?.PlayerSquad != null && Session.PlayerSquad.Count > 0 ? Session.PlayerSquad[0] : null;
                bool heldByStatus = heroUnit != null && heroUnit.Statuses != null && heroUnit.Statuses.Count > 0
                    && MapStatusRules.MoveSpeedMultiplier(heroUnit.Statuses) <= 0.01f;
                if (!heldByCombat && !heldByStatus)
                {
                    HeroStatusMoveMultiplier = 1f;
                    if (Application.isPlaying && Time.unscaledTime >= _nextStatusMultWarnTime)
                    {
                        _nextStatusMultWarnTime = Time.unscaledTime + 3f;
                        Debug.LogWarning("[KharDunMove] HeroStatusMoveMultiplier preso em <= 0.01 sem cast/root/status ativo; restaurado para 1.0.");
                    }
                    return 1f;
                }
            }
            return m;
        }

        private bool ApplyMovementStep(Vector2 move, float dt, bool isSprinting)
        {
            bool moved = false;
            Vector3 actualVelocity = Vector3.zero;

            if (!IsFiniteWorldXZ(CameraFocusPoint) || float.IsNaN(CameraFocusPoint.y) || float.IsInfinity(CameraFocusPoint.y)
                || float.IsNaN(_currentHeroGroundY) || float.IsInfinity(_currentHeroGroundY))
            {
                Vector3 safeSpawn = ResolveDefaultSpawnPoint();
                _currentHeroGroundY = float.IsNaN(safeSpawn.y) || float.IsInfinity(safeSpawn.y) ? 0f : safeSpawn.y;
                CameraFocusPoint = new Vector3(safeSpawn.x, _currentHeroGroundY, safeSpawn.z);
                if (_heroActor != null)
                    _heroActor.position = new Vector3(safeSpawn.x, _currentHeroGroundY + _heroJumpOffsetY + _heroFootOffsetY, safeSpawn.z);
            }

            bool isMounted = IsHeroMountedOnFrontier;
            bool isFlying = IsHeroFlyingOnFrontier;

            // Recuperação automática caso a posição atual esteja fora da malha andável (ignorada em voo para não puxar de volta ao solo)
            if (!isFlying && !IsWorldPointStandable(CameraFocusPoint, out _))
            {
                bool recovered =
                    HeroRuntimeSpawnAndLocomotion.SnapToNearestWalkable(CameraFocusPoint, IsWorldPointStandable, out Vector3 snapped, out float snapGridY, 9.6f)
                    || HeroRuntimeSpawnAndLocomotion.SnapToNearestWalkable(CameraFocusPoint, IsWorldPointStandable, out snapped, out snapGridY, 24.0f)
                    || HeroRuntimeSpawnAndLocomotion.SnapToNearestWalkable(CameraFocusPoint, IsWorldPointWalkable, out snapped, out snapGridY, 24.0f);
                if (recovered)
                {
                    float snapRealY = HeroRuntimeSpawnAndLocomotion.SampleGroundY(snapped, snapGridY, _heroActor, _partnerActor, ExplorationMaxStepUpMeters, _currentHeroGroundY);
                    _currentHeroGroundY = snapRealY;
                    CameraFocusPoint = new Vector3(snapped.x, snapRealY, snapped.z);
                    if (_heroActor != null)
                        _heroActor.position = new Vector3(snapped.x, snapRealY + _heroJumpOffsetY + _heroFootOffsetY, snapped.z);
                }
                else if (Application.isPlaying && Time.unscaledTime >= _nextUnstickWarnTime)
                {
                    _nextUnstickWarnTime = Time.unscaledTime + 3f;
                    Debug.LogWarning($"[KharDunMove] Falha ao encontrar ponto andável próximo a ({CameraFocusPoint.x:0.0}, {CameraFocusPoint.z:0.0}) num raio de 24 m.");
                }
            }

            if (move.sqrMagnitude > 0.001f)
            {
                Quaternion flatYaw = Quaternion.Euler(0f, _currentYawDegrees, 0f);
                Vector3 dir = flatYaw * Vector3.forward * move.y + flatYaw * Vector3.right * move.x;
                if (dir.sqrMagnitude > 1f) dir.Normalize();

                // Speed · Fluxo de Movimento (+1%/pt): escala a velocidade real; a animação recebe a velocidade
                // medida (actualVelocity) e casa a passada do clip com ela — sem patinar (ver EffectiveHeroMoveSpeed).
                float spd = isSprinting ? EffectiveHeroMoveSpeed * 1.38f : EffectiveHeroMoveSpeed;
                if (isMounted)
                {
                    spd = TerraNovaLocomotionRules.ComputeEffectiveSpeedMetersPerSec(
                        isCrouching: false,
                        isWalking: false,
                        isSprinting: isSprinting,
                        waterMult: 1f,
                        speedStatMult: Session != null ? Session.HeroMovementSpeedMultiplier : 1f,
                        mountSpeedOverrideMetersPerSec: Session.ActiveMountSpeedMetersPerSec);
                }
                spd *= ResolveSafeHeroStatusMoveMultiplier(); // Slow 0,5x / congelado 0x (com guarda contra valor preso)
                Vector3 rawDelta = dir * (spd * dt);
                Vector3 bodySlidDelta = isFlying ? rawDelta : SlideHeroDeltaAroundSolidBodies(CameraFocusPoint, rawDelta);

                bool stepAccepted = HeroRuntimeSpawnAndLocomotion.TryMoveWithSlide(
                    CameraFocusPoint, bodySlidDelta, IsWorldPointWalkableForMove, out Vector3 nextPos, out float gridY);

                // Se o desvio tangencial em torno de um corpo empurrou para outro corpo/prop, tenta o delta original
                // (ainda validando corpos sólidos e obstáculos dentro de IsWorldPointWalkableForMove).
                if (!stepAccepted && (bodySlidDelta - rawDelta).sqrMagnitude > 1e-8f)
                {
                    stepAccepted = HeroRuntimeSpawnAndLocomotion.TryMoveWithSlide(
                        CameraFocusPoint, rawDelta, IsWorldPointWalkableForMove, out nextPos, out gridY);
                }

                // Se ainda bloqueado mas já sobrepondo prop sólido, testa saída radial validada (sem atravessar penhasco/barreira).
                if (!isFlying && !stepAccepted && spd * dt > 1e-6f)
                {
                    float escapeGroundY = IsWorldPointWalkable(CameraFocusPoint, out float egY)
                        ? ResolveObstacleSweepGroundY(CameraFocusPoint, egY, _currentHeroGroundY)
                        : _currentHeroGroundY;
                    if (CharacterCollisionSweep.TryGetOverlapEscapeDirectionXZ(
                            CameraFocusPoint, escapeGroundY, out Vector3 escapeDir,
                            CharacterCollisionSweep.DefaultRadius, CharacterCollisionSweep.DefaultHeight,
                            ExplorationMaxStepUpMeters, _heroActor, _partnerActor, _extraAllyActor))
                    {
                        float escapeLen = Mathf.Max(spd * dt, 0.08f);
                        stepAccepted = HeroRuntimeSpawnAndLocomotion.TryMoveWithSlide(
                            CameraFocusPoint, escapeDir * escapeLen, IsWorldPointWalkableForMove, out nextPos, out gridY);
                    }
                }

                if (stepAccepted)
                {
                    float realGroundY = HeroRuntimeSpawnAndLocomotion.SampleGroundY(nextPos, gridY, _heroActor, _partnerActor, ExplorationMaxStepUpMeters, _currentHeroGroundY);
                    Vector3 prevFlat = new Vector3(CameraFocusPoint.x, 0f, CameraFocusPoint.z);
                    Vector3 nextFlat = new Vector3(nextPos.x, 0f, nextPos.z);
                    Vector3 stepFlat = nextFlat - prevFlat;
                    if (dt > 0.0001f)
                        actualVelocity = stepFlat / dt;
                    moved = stepFlat.sqrMagnitude > 0.000001f;

                    _currentHeroGroundY = realGroundY;
                    CameraFocusPoint = new Vector3(nextPos.x, realGroundY, nextPos.z);

                    if (_heroActor != null)
                    {
                        _heroActor.position = new Vector3(nextPos.x, realGroundY + _heroJumpOffsetY + _heroFootOffsetY, nextPos.z);
                        // Olha para a direção PEDIDA (input), não para o passo deslizado: ao raspar numa borda/prop o
                        // passo alterna entre eixos e o corpo tremia/torcia na diagonal.
                        Vector3 lookDir = dir.sqrMagnitude > 0.0001f ? dir.normalized : stepFlat.normalized;
                        if (lookDir.sqrMagnitude > 0.001f)
                            _heroActor.rotation = Quaternion.Slerp(_heroActor.rotation, Quaternion.LookRotation(lookDir, Vector3.up), Mathf.Clamp01(dt * 14f));
                    }
                }

                if (moved)
                {
                    _blockedMoveContinuousSeconds = 0f;
                }
                else
                {
                    _blockedMoveContinuousSeconds += dt;
                    if (_blockedMoveContinuousSeconds >= 1.5f && Application.isPlaying && Time.unscaledTime >= _nextBlockedMoveDiagTime)
                    {
                        _nextBlockedMoveDiagTime = Time.unscaledTime + 3f;
                        LogBlockedMoveDiagnostic(CameraFocusPoint + rawDelta);
                    }
                }
            }
            else
            {
                _blockedMoveContinuousSeconds = 0f;
                if (_heroActor != null)
                {
                    // Mantém aterramento exato mesmo parado
                    float realGroundY = HeroRuntimeSpawnAndLocomotion.SampleGroundY(CameraFocusPoint, _currentHeroGroundY, _heroActor, _partnerActor, ExplorationMaxStepUpMeters, _currentHeroGroundY);
                    _currentHeroGroundY = realGroundY;
                    _heroActor.position = new Vector3(CameraFocusPoint.x, realGroundY + _heroJumpOffsetY + _heroFootOffsetY, CameraFocusPoint.z);
                }
            }

            // Pulo com Espaço (padrão global em todas as cenas)
            bool canJumpInput = !IsWorldFrozenByUi
                && !isMounted
                && !UIInputBlocker.AreGameplayKeysBlocked
                && HeroInputLockSeconds <= 0f
                && (_worldCombat == null || !_worldCombat.IsHeroRooted)
                && (_heroAnim == null || !_heroAnim.IsDead);
            if (canJumpInput && _heroJumpOffsetY <= 0.02f && _heroJumpVelocityY <= 0f && DesktopInputRouter.WasJumpPressed())
            {
                _heroJumpVelocityY = HeroJumpVelocity;
                _heroAnim?.TriggerJump(actualVelocity.magnitude > 1.5f);
            }
            if (_heroJumpOffsetY > 0f || _heroJumpVelocityY > 0f)
            {
                _heroJumpOffsetY += _heroJumpVelocityY * dt;
                _heroJumpVelocityY -= HeroJumpGravity * dt;
                if (_heroJumpOffsetY <= 0f)
                {
                    _heroJumpOffsetY = 0f;
                    _heroJumpVelocityY = 0f;
                }
                if (_heroActor != null)
                    _heroActor.position = new Vector3(CameraFocusPoint.x, _currentHeroGroundY + _heroJumpOffsetY + _heroFootOffsetY, CameraFocusPoint.z);
            }

            LastHeroVelocity = actualVelocity;

            // Atualiza animação padrão Mixamo do herói (Idle / Walk / Run / Sprint)
            HeroRuntimeSpawnAndLocomotion.DriveExplorationAnimation(_heroAnim, actualVelocity, _currentHeroGroundY, dt, isSprinting, EffectiveHeroMoveSpeed);
            if (!isMounted && _heroActor != null && Application.isPlaying && _heroJumpOffsetY <= 0.02f)
            {
                _heroFootOffsetY = HeroRuntimeSpawnAndLocomotion.RefineFootOffsetForCurrentPose(
                    _heroActor, _heroAnim, _heroFootOffsetY, _currentHeroGroundY, dt);
            }

            // Parceiro (Valerius Korr em B e C) acompanha suavemente e aterrado no piso 3D (caído fica onde caiu).
            // Com a party ativa quem move é o PartyCompanionDirector (A*, corrida, teleporte de alcance, IA).
            bool partyMovesPartner = _party != null && _party.OwnsPartnerMovement;
            bool partnerHeld = _worldCombat != null && _worldCombat.IsPartnerHeldInPlace; // raízes / Pausa Tática
            var partnerFollowUnit = _partnerActor != null ? GetActiveUnitForActor(_partnerActor) : null;
            bool partnerAliveForFollow = (_partnerAnim == null || !_partnerAnim.IsDead)
                && (partnerFollowUnit == null || (!partnerFollowUnit.IsDowned && partnerFollowUnit.CurrentHp > 0));
            if (!partyMovesPartner && !partnerHeld && _partnerActor != null && _heroActor != null && partnerAliveForFollow)
                StepCompanionFollow(_partnerActor, _partnerAnim, _partnerFootOffsetY, ref _fallbackPartnerVy, 2.1f, 0f, dt, isSprinting);

            // Protagonista oficial (Kael/Aelira) como 2º acompanhante: ao lado oposto, sem IA de combate de mundo
            var extraFollowUnit = _extraAllyActor != null ? ExtraAllyUnit : null;
            bool extraAliveForFollow = (_extraAllyAnim == null || !_extraAllyAnim.IsDead)
                && (extraFollowUnit == null || (!extraFollowUnit.IsDowned && extraFollowUnit.CurrentHp > 0));
            if (_extraAllyActor != null && _heroActor != null && extraAliveForFollow
                && !(_worldCombat != null && _worldCombat.ExtraAllyInCombat)) // lutando: quem move é a IA de combate do 3º membro
            {
                float extraFlat = CompanionEscortRules.FlatDistance(_extraAllyActor.position.x, _extraAllyActor.position.z, _heroActor.position.x, _heroActor.position.z);
                if (extraFlat > CompanionEscortRules.SoftTeleportMeters)
                    PlaceExtraAllyBesideHero();
                else
                    StepCompanionFollow(_extraAllyActor, _extraAllyAnim, _extraAllyFootOffsetY, ref _extraAllyVy, 2.5f, -1.5f, dt, isSprinting);
            }

            return moved;
        }

        /// <summary>
        /// Seguir suave e aterrado no piso 3D (sem IA do diretor): usado pelo parceiro de mundo e pelo seguidor extra
        /// (protagonista Kael/Aelira quando o Valerius ocupa o slot de parceiro).
        /// </summary>
        private void StepCompanionFollow(Transform actor, HeroAnimationController anim, float footOffsetY, ref float fallbackVy,
            float behindMeters, float lateralMeters, float dt, bool sprinting)
        {
            if (actor == null || !actor.gameObject.activeInHierarchy || _heroActor == null) return;
            Vector3 heroRight = new Vector3(_heroActor.forward.z, 0f, -_heroActor.forward.x);
            Vector3 desiredP = new Vector3(
                _heroActor.position.x - _heroActor.forward.x * behindMeters + heroRight.x * lateralMeters,
                _currentHeroGroundY,
                _heroActor.position.z - _heroActor.forward.z * behindMeters + heroRight.z * lateralMeters);
            Vector3 partnerFlat = new Vector3(actor.position.x, 0f, actor.position.z);
            Vector3 desiredFlat = new Vector3(desiredP.x, 0f, desiredP.z);
            float curFeetY = actor.position.y - footOffsetY;
            float dist = Vector3.Distance(partnerFlat, desiredFlat);
            float heroFlatDist = Vector2.Distance(
                new Vector2(_heroActor.position.x, _heroActor.position.z),
                new Vector2(partnerFlat.x, partnerFlat.z));
            Vector3 partnerVel = Vector3.zero;
            Vector3 newFlat = partnerFlat;

            if (dist > 0.45f || heroFlatDist < PartnerFollowRules.MinHeroSeparationMeters)
            {
                Vector3 candFlat = dist > 0.45f
                    ? Vector3.Lerp(partnerFlat, desiredFlat, Mathf.Clamp01(dt * 5.2f))
                    : partnerFlat;
                float cx = candFlat.x, cz = candFlat.z;
                PartnerFollowRules.ResolveHeroSeparation(_heroActor.position.x, _heroActor.position.z, ref cx, ref cz);
                Vector3 slid = SlideActorAroundSolidBodies(actor, new Vector3(partnerFlat.x, curFeetY, partnerFlat.z), new Vector3(cx, curFeetY, cz));
                candFlat = new Vector3(slid.x, 0f, slid.z);

                if (IsWorldPointWalkable(new Vector3(candFlat.x, curFeetY, candFlat.z), out float pgY)
                    && pgY - curFeetY <= ExplorationMaxStepUpMeters + 0.25f)
                {
                    CharacterCollisionSweep.TrySweep(
                        partnerFlat, candFlat, Mathf.Max(curFeetY, pgY), out Vector3 stopped,
                        CharacterCollisionSweep.DefaultRadius, CharacterCollisionSweep.DefaultHeight,
                        ExplorationMaxStepUpMeters, CharacterCollisionSweep.DefaultSkinMeters,
                        actor, _heroActor, _partnerActor, _extraAllyActor);
                    newFlat = new Vector3(stopped.x, 0f, stopped.z);
                    if (dt > 0.0001f) partnerVel = (newFlat - partnerFlat) / dt;
                }
                Vector3 toHero = new Vector3(_heroActor.position.x - newFlat.x, 0f, _heroActor.position.z - newFlat.z);
                if (toHero.sqrMagnitude > 0.01f)
                    actor.rotation = Quaternion.Slerp(actor.rotation, Quaternion.LookRotation(toHero.normalized, Vector3.up), Mathf.Clamp01(dt * 10f));
            }

            float fallbackGridY = IsWorldPointWalkable(new Vector3(newFlat.x, curFeetY, newFlat.z), out float fgY) ? fgY : curFeetY;
            float targetGroundY = HeroRuntimeSpawnAndLocomotion.SampleGroundY(new Vector3(newFlat.x, Mathf.Max(fallbackGridY, curFeetY), newFlat.z), fallbackGridY, actor, _heroActor, ExplorationMaxStepUpMeters, curFeetY);
            float resolvedFeetY;
            if (targetGroundY < curFeetY - 0.12f && curFeetY - targetGroundY < 6.0f)
            {
                fallbackVy = Mathf.Max(fallbackVy - 24f * dt, -36f);
                resolvedFeetY = curFeetY + fallbackVy * dt;
                if (resolvedFeetY <= targetGroundY) { resolvedFeetY = targetGroundY; fallbackVy = 0f; }
            }
            else
            {
                resolvedFeetY = Mathf.Abs(targetGroundY - curFeetY) > 6.0f
                    ? targetGroundY
                    : Mathf.MoveTowards(curFeetY, targetGroundY, 10f * dt);
                fallbackVy = 0f;
            }
            actor.position = new Vector3(newFlat.x, resolvedFeetY + footOffsetY, newFlat.z);
            HeroRuntimeSpawnAndLocomotion.DriveExplorationAnimation(anim, partnerVel, resolvedFeetY, dt, sprinting, EffectiveHeroMoveSpeed);
        }

        // Degrau máximo que o herói sobe andando: 1 degrau do grid (0,45 m) + folga. Blocos/rochas mais altos que isso
        // são obstáculos (antes o raycast aceitava até +2,2 m e o herói "escalava" os blocos de parede).
        private const float ExplorationMaxStepUpMeters = 0.6f;

        private bool IsWorldPointAllowedForFlight(Vector3 worldPos, out float groundY)
        {
            groundY = worldPos.y;
            if (SceneKind != KharDunSceneKind.CenarioA_CrateraDaNave || !IsFiniteWorldXZ(worldPos))
                return false;

            if (IsInsideCenarioAGrid(worldPos, out int gx, out int gy) && _gridA != null)
            {
                groundY = _gridA.GetWorldYAt(gx, gy);
                return true;
            }

            if (_openFrontierExtension != null && KharDunOpenFrontierWorldData.IsInsideFrontierBounds(worldPos.x, worldPos.z))
            {
                groundY = KharDunOpenFrontierWorldData.SampleFrontierTerrainY(worldPos.x, worldPos.z);
                return true;
            }

            return false;
        }

        private bool IsWorldPointWalkableForMove(Vector3 worldPos, out float groundY)
        {
            if (IsHeroFlyingOnFrontier)
                return IsWorldPointAllowedForFlight(worldPos, out groundY);

            if (!IsWorldPointWalkable(worldPos, out groundY)) return false;
            // Sem pulo de penhasco: só passa para a célula vizinha se o desnível for ≤ 1 degrau (rampa/escada)
            // terrainOnly: o prop é testado pela cápsula abaixo; a célula inteira de 3,2 m "bloqueada por prop"
            // (só para o A* do clique) não pode virar parede invisível no movimento contínuo.
            if (!CanMoveOnCenarioAOrNav(CameraFocusPoint, worldPos, groundY, terrainOnly: true)) return false;
            // Monstro vivo, companheiro ou NPC é corpo sólido: ninguém atravessa o corpo de outro (afastar/contornar é livre).
            if (_worldCombat != null && _worldCombat.IsHeroMoveBlockedByEnemyBody(CameraFocusPoint, worldPos)) return false;
            if (IsHeroMoveBlockedByFriendlyOrNpcBody(CameraFocusPoint, worldPos)) return false;
            return !IsMoveBlockedByObstacle(CameraFocusPoint, worldPos, groundY);
        }

        private void LogBlockedMoveDiagnostic(Vector3 probePos)
        {
            bool gridWalkable = IsWorldPointWalkable(probePos, out float probeGridY);
            bool terrainAllowed = gridWalkable && CanMoveOnCenarioAOrNav(CameraFocusPoint, probePos, probeGridY, terrainOnly: true);
            bool navBlocked = _nav != null && !_nav.CanMoveWorld(CameraFocusPoint.x, CameraFocusPoint.z, probePos.x, probePos.z, terrainOnly: false);
            bool enemyConflict = _worldCombat != null && _worldCombat.IsHeroMoveBlockedByEnemyBody(CameraFocusPoint, probePos);
            bool bodyConflict = enemyConflict || IsHeroMoveBlockedByFriendlyOrNpcBody(CameraFocusPoint, probePos);
            float sweepGroundY = ResolveObstacleSweepGroundY(CameraFocusPoint, gridWalkable ? probeGridY : _currentHeroGroundY, _currentHeroGroundY);
            Collider col = CharacterCollisionSweep.FindFirstBlockingColliderAt(
                probePos, sweepGroundY,
                CharacterCollisionSweep.DefaultRadius, CharacterCollisionSweep.DefaultHeight,
                ExplorationMaxStepUpMeters, _heroActor, _partnerActor, _extraAllyActor);
            string colInfo;
            if (col != null)
            {
                string visualRootName = col.TryGetComponent<ColliderVisualRootLink>(out var link) && link.VisualRoot != null
                    ? link.VisualRoot.name
                    : "(none)";
                Bounds b = col.bounds;
                colInfo = $"{col.name} [visualRoot={visualRootName}, size=({b.size.x:0.00},{b.size.y:0.00},{b.size.z:0.00})]";
            }
            else
            {
                colInfo = "(none)";
            }

            Debug.LogWarning(
                $"[KharDunMove] Movimento bloqueado por {_blockedMoveContinuousSeconds:0.0}s em ({CameraFocusPoint.x:0.00}, {CameraFocusPoint.z:0.00}) -> ({probePos.x:0.00}, {probePos.z:0.00}) | gridWalkable={gridWalkable} terrainAllowed={terrainAllowed} navBlocked={navBlocked} bodyConflict={bodyConflict} blockingCollider={colInfo}");
        }

        // ===================== Clique-para-mover (A* no grid andável) =====================
        public bool SetClickMoveDestination(Vector3 worldGoal, float stopDistance)
        {
            if (_nav == null) return false;
            var path = new List<NavPoint>();
            if (!_nav.FindPathWorld(CameraFocusPoint.x, CameraFocusPoint.z, worldGoal.x, worldGoal.z, path) || path.Count == 0)
                return false;
            _clickPath.Clear();
            _clickPath.AddRange(path);
            _clickPathIdx = _clickPath.Count > 1 ? 1 : 0;
            // Se o clique caiu numa célula andável, vai até o ponto exato; senão para no centro da célula andável mais próxima
            bool goalCellOk = _nav.WorldToCell(worldGoal.x, worldGoal.z, out int gx, out int gy) && _nav.IsWalkable(gx, gy);
            var last = _clickPath[_clickPath.Count - 1];
            _clickGoal = goalCellOk ? new Vector3(worldGoal.x, 0f, worldGoal.z) : new Vector3(last.X, 0f, last.Z);
            _clickStopDist = Mathf.Max(0.15f, stopDistance);
            _clickStuckTimer = 0f;
            if (_tutorial != null && _tutorial.IsVisible)
                _tutorial.Notify(GameplayTutorialAction.Move);
            return true;
        }

        public void ClearClickMove()
        {
            _clickPath.Clear();
            _clickPathIdx = 0;
            _clickGoal = Vector3.zero;
            _clickStuckTimer = 0f;
        }

        private bool CanStartMapDoubleClickWalk()
        {
            if (_heroActor == null) return false;
            if (_heroAnim != null && _heroAnim.IsDead) return false;
            var leader = Session?.PlayerSquad != null && Session.PlayerSquad.Count > 0 ? Session.PlayerSquad[0] : null;
            if (leader != null && (leader.IsDowned || leader.CurrentHp <= 0)) return false;
            if (HeroInputLockSeconds > 0f) return false;
            if (_worldCombat != null && _worldCombat.IsHeroRooted) return false;
            if (MapTransitionLoadingController.IsAnyTransitioning) return false;
            if (CutsceneVideoOverlay != null && CutsceneVideoOverlay.IsPlaying) return false;
            if (SlowMoDilemmaOverlay != null && SlowMoDilemmaOverlay.IsActive) return false;
            if (_knightIntro != null && _knightIntro.IsBlockingInput) return false;
            if (_balloonDialogue != null && _balloonDialogue.IsActive) return false;
            if (_pillarPuzzle != null && _pillarPuzzle.IsBlockingInput) return false;
            if (_leapOfFaith != null && _leapOfFaith.IsLeaping) return false;
            // Nao bloqueia por MenuOpenState.BigMapOpen nem gameplayUi.IsBlockingWorld():
            // o minimapa chama este metodo logo antes de fechar o mapa [M].
            return true;
        }

        private void SetDirectClickMoveDestination(float worldX, float worldY, float worldZ, float stopDistance)
        {
            _clickPath.Clear();
            _clickPath.Add(new NavPoint(worldX, worldY, worldZ, -1, -1));
            _clickPathIdx = 0;
            _clickGoal = new Vector3(worldX, 0f, worldZ);
            _clickStopDist = Mathf.Max(0.15f, stopDistance);
            _clickStuckTimer = 0f;
            if (_tutorial != null && _tutorial.IsVisible)
                _tutorial.Notify(GameplayTutorialAction.Move);
        }

        internal bool TryNavigateToMapWorldPoint(float worldX, float worldZ)
        {
            var requested = new Vector3(worldX, 0f, worldZ);
            if (!IsFiniteWorldXZ(requested)) return false;
            if (!CanStartMapDoubleClickWalk()) return false;

            float stopDist = MapDoubleClickWalkRules.DefaultArrivalDistanceMeters;
            bool isFrontierScene = SceneKind == KharDunSceneKind.CenarioA_CrateraDaNave && _openFrontierExtension != null;
            bool clickInsideCore = SceneKind == KharDunSceneKind.CenarioA_CrateraDaNave
                && _gridA != null
                && IsInsideCenarioAGrid(requested, out _, out _);

            if (_nav != null && MapDoubleClickWalkRules.TryResolveGridDestination(
                    _nav, worldX, worldZ, MapDoubleClickWalkRules.DefaultSnapRadiusCells,
                    out float resolvedX, out float resolvedZ))
            {
                if (SetClickMoveDestination(new Vector3(resolvedX, _currentHeroGroundY, resolvedZ), stopDist))
                    return true;

                // Heroi na fronteira aberta voltando para um ponto valido do grid central (_gridA)
                if (isFrontierScene && !IsInsideCenarioAGrid(CameraFocusPoint, out _, out _))
                {
                    float resolvedY = IsWorldPointWalkable(new Vector3(resolvedX, 0f, resolvedZ), out float ry)
                        ? ry
                        : _currentHeroGroundY;
                    SetDirectClickMoveDestination(resolvedX, resolvedY, resolvedZ, stopDist);
                    return true;
                }
                return false;
            }

            if (clickInsideCore || !isFrontierScene) return false;
            // Rejeita tambem a faixa externa de InnerCore ([-4,234]x[-4,145]) onde SampleFrontierTerrainY afunda para -1.8m;
            // nao corta frontierY <= -1.0m globalmente porque o Oasis de Sal e as bordas do horizonte descem abaixo de -1.0m.
            if (KharDunOpenFrontierWorldData.IsInsideCoreCenarioA(worldX, worldZ, 0f)) return false;
            if (!KharDunOpenFrontierWorldData.IsInsideFrontierBounds(worldX, worldZ)) return false;
            if (!IsWorldPointWalkable(requested, out float frontierY)) return false;
            if (float.IsNaN(frontierY) || float.IsInfinity(frontierY)) return false;

            SetDirectClickMoveDestination(worldX, frontierY, worldZ, stopDist);
            return true;
        }

        internal bool TryGetActiveMapWalkDestination(out float worldX, out float worldZ)
        {
            if (HasActiveClickMove && IsClickMoving
                && !float.IsNaN(_clickGoal.x) && !float.IsInfinity(_clickGoal.x)
                && !float.IsNaN(_clickGoal.z) && !float.IsInfinity(_clickGoal.z))
            {
                worldX = _clickGoal.x;
                worldZ = _clickGoal.z;
                return true;
            }
            worldX = 0f;
            worldZ = 0f;
            return false;
        }

        private Vector2 ComputeClickMoveInput()
        {
            Vector3 flat = new Vector3(CameraFocusPoint.x, 0f, CameraFocusPoint.z);
            if (MapDoubleClickWalkRules.HasArrivedXZ(CameraFocusPoint.x, CameraFocusPoint.z, _clickGoal.x, _clickGoal.z, _clickStopDist))
            {
                ClearClickMove();
                return Vector2.zero;
            }
            Vector3 wp;
            while (true)
            {
                bool last = _clickPathIdx >= _clickPath.Count - 1;
                var p = _clickPath[Mathf.Min(_clickPathIdx, _clickPath.Count - 1)];
                wp = last ? _clickGoal : new Vector3(p.X, 0f, p.Z);
                if (!last && Vector3.Distance(flat, wp) < 0.35f) { _clickPathIdx++; continue; }
                break;
            }
            Vector3 dir = wp - flat;
            if (dir.sqrMagnitude < 0.0001f) { ClearClickMove(); return Vector2.zero; }
            dir.Normalize();
            // Converte direção do mundo para o espaço da câmera (o passo de movimento usa entrada relativa à câmera)
            Quaternion flatYaw = Quaternion.Euler(0f, _currentYawDegrees, 0f);
            Vector3 fwd = flatYaw * Vector3.forward, right = flatYaw * Vector3.right;
            return new Vector2(Vector3.Dot(dir, right), Vector3.Dot(dir, fwd));
        }

        public void FaceHeroTowards(Vector3 worldPos)
        {
            if (_heroActor == null) return;
            Vector3 d = new Vector3(worldPos.x - _heroActor.position.x, 0f, worldPos.z - _heroActor.position.z);
            if (d.sqrMagnitude > 0.0001f) _heroActor.rotation = Quaternion.LookRotation(d.normalized, Vector3.up);
        }

        private float ResolveObstacleSweepGroundY(Vector3 fromPos, float toGridY, float currentGroundY)
        {
            bool hasCurrent = !float.IsNaN(currentGroundY) && !float.IsInfinity(currentGroundY);
            bool hasTo = !float.IsNaN(toGridY) && !float.IsInfinity(toGridY);
            if (!hasTo) return hasCurrent ? currentGroundY : 0f;
            if (!hasCurrent) return toGridY;

            // Se a própria grade desce (rampa/degrau descendente), abaixa a cápsula na mesma proporção
            // sem derrubar o ator que estiver numa escada/ponte 3D elevada acima de um grid plano.
            if (IsWorldPointWalkable(fromPos, out float fromGridY) && toGridY < fromGridY - 0.02f)
            {
                float drop = fromGridY - toGridY;
                if (drop <= ExplorationMaxStepUpMeters + 0.05f)
                    return Mathf.Max(toGridY, currentGroundY - drop);
            }

            return Mathf.Max(toGridY, currentGroundY);
        }

        private bool HasBlockingObstacleAt(Vector3 worldPos, float gridGroundY)
        {
            float dx = worldPos.x - CameraFocusPoint.x;
            float dz = worldPos.z - CameraFocusPoint.z;
            float groundY = (dx * dx + dz * dz) <= 4.0f
                ? ResolveObstacleSweepGroundY(CameraFocusPoint, gridGroundY, _currentHeroGroundY)
                : gridGroundY;
            // Cápsula do corpo (não um raio no centro do pé): o herói não entra no meio de uma coluna
            // só porque o eixo XZ não acertou a malha.
            return CharacterCollisionSweep.IsBlockedAt(
                worldPos, groundY,
                CharacterCollisionSweep.DefaultRadius, CharacterCollisionSweep.DefaultHeight,
                ExplorationMaxStepUpMeters, _heroActor, _partnerActor, _extraAllyActor);
        }

        private bool IsMoveBlockedByObstacle(Vector3 fromPos, Vector3 toPos, float gridGroundY)
        {
            float groundY = ResolveObstacleSweepGroundY(fromPos, gridGroundY, _currentHeroGroundY);
            return CharacterCollisionSweep.IsMoveBlockedBySolid(
                fromPos, toPos, groundY,
                CharacterCollisionSweep.DefaultRadius, CharacterCollisionSweep.DefaultHeight,
                ExplorationMaxStepUpMeters, _heroActor, _partnerActor, _extraAllyActor);
        }

        /// <summary>Célula andável e a cápsula do corpo não penetra um prop (usado no spawn/snap).</summary>
        public bool IsWorldPointStandable(Vector3 worldPos, out float groundY)
        {
            if (!IsWorldPointWalkable(worldPos, out groundY)) return false;
            return !HasBlockingObstacleAt(worldPos, groundY);
        }

        private static bool IsFiniteWorldXZ(Vector3 worldPos)
            => !float.IsNaN(worldPos.x) && !float.IsNaN(worldPos.z)
               && !float.IsInfinity(worldPos.x) && !float.IsInfinity(worldPos.z);

        private bool IsInsideCenarioAGrid(Vector3 worldPos, out int gx, out int gy)
        {
            gx = Mathf.FloorToInt(worldPos.x / KharDunCenarioAGridData.TileSizeMeters);
            gy = (KharDunCenarioAGridData.Height - 1) - Mathf.FloorToInt(worldPos.z / KharDunCenarioAGridData.TileSizeMeters);
            return gx >= 0 && gx < KharDunCenarioAGridData.Width && gy >= 0 && gy < KharDunCenarioAGridData.Height;
        }

        private bool CanMoveOnCenarioAOrNav(Vector3 from, Vector3 to, float toGroundY, bool terrainOnly)
        {
            if (SceneKind == KharDunSceneKind.CenarioA_CrateraDaNave && _gridA != null && _openFrontierExtension != null)
            {
                if (!IsFiniteWorldXZ(from) || !IsFiniteWorldXZ(to)) return false;
                bool fromInCore = IsInsideCenarioAGrid(from, out int fgx, out int fgy);
                bool toInCore = IsInsideCenarioAGrid(to, out _, out _);
                if (!fromInCore || !toInCore)
                {
                    if (!KharDunOpenFrontierWorldData.IsInsideFrontierBounds(to.x, to.z))
                        return false;
                    // Fora da grade 72x44, valida pelo relevo continuo da fronteira aberta (evita travamento pos-fast-travel).
                    float fromY = fromInCore
                        ? _gridA.GetWorldYAt(fgx, fgy)
                        : KharDunOpenFrontierWorldData.SampleFrontierTerrainY(from.x, from.z);
                    return Mathf.Abs(toGroundY - fromY) <= 1.5f;
                }
            }
            return _nav == null || _nav.CanMoveWorld(from.x, from.z, to.x, to.z, terrainOnly: terrainOnly);
        }

        private bool IsWorldPointWalkable(Vector3 worldPos, out float groundY)
        {
            groundY = worldPos.y;
            if (!IsFiniteWorldXZ(worldPos)) return false;
            if (SceneKind == KharDunSceneKind.CenarioA_CrateraDaNave && _gridA != null)
            {
                if (!IsInsideCenarioAGrid(worldPos, out int gx, out int gy))
                {
                    if (_openFrontierExtension != null && KharDunOpenFrontierWorldData.IsInsideFrontierBounds(worldPos.x, worldPos.z))
                    {
                        groundY = KharDunOpenFrontierWorldData.SampleFrontierTerrainY(worldPos.x, worldPos.z);
                        return true;
                    }
                    return false;
                }
                if (!_gridA.Walkable[gx, gy]) return false;
                groundY = _gridA.GetWorldYAt(gx, gy);
                return true;
            }
            if (SceneKind == KharDunSceneKind.CenarioB_CavernaDos4Pilares && _gridB != null)
            {
                int gx = Mathf.FloorToInt(worldPos.x / KharDunCenarioBGridData.TileSizeMeters);
                int gy = (KharDunCenarioBGridData.Height - 1) - Mathf.FloorToInt(worldPos.z / KharDunCenarioBGridData.TileSizeMeters);
                bool bridgeUp = Session?.Chapter01Trilogy != null && Session.Chapter01Trilogy.CenarioBCrystalBridgeMaterialized;
                if (!_gridB.IsWalkable(gx, gy, bridgeUp)) return false;
                groundY = _gridB.GetWorldYAt(gx, gy);
                return true;
            }
            if (SceneKind == KharDunSceneKind.CenarioC_CidadeDoKoorEColosso && _gridC != null)
            {
                if (!KharDunCenarioCGridData.TryWorldToCell(worldPos.x, worldPos.z, out int gx, out int gy)) return false;
                if (!_gridC.Walkable[gx, gy]) return false;
                groundY = _gridC.GetWorldYAt(gx, gy);
                return true;
            }
            return true;
        }

        // ===================== Valerius Korr: vídeo de introdução (1×) e entrada na party =====================
        /// <summary>Herói a ~5 m do mestre no topo do morro: toca o vídeo uma vez por save. True se começou agora.</summary>
        private bool TickValeriusIntroTrigger()
        {
            if (SceneKind != KharDunSceneKind.CenarioA_CrateraDaNave || _meditationHill == null || Session?.Chapter01Trilogy == null)
                return false;
            var prog = Session.Chapter01Trilogy;
            Vector3 seat = _meditationHill.MentorSeatPoint;
            bool within = MeditatingMentorCutsceneRules.IsWithinTrigger(
                CameraFocusPoint.x, _currentHeroGroundY, CameraFocusPoint.z, seat.x, seat.y, seat.z);
            if (!within) { _valeriusIntroArmed = true; return false; }
            // Já disparou nesta visita ao raio (ex.: modal de entrada recusado): só de novo depois de sair e voltar
            if (!_valeriusIntroArmed) return false;
            bool playing = (CutsceneVideoOverlay != null && CutsceneVideoOverlay.IsPlaying) ||
                           (_balloonDialogue != null && _balloonDialogue.IsActive);
            if (MeditatingMentorCutsceneRules.ShouldTriggerIntro(within, false,
                    prog.HasWatchedCutscene(MeditatingMentorCutsceneRules.ValeriusIntroCutsceneId),
                    prog.ValeriusKorrRecruited, playing))
            {
                BeginValeriusIntroWithFade();
                return true;
            }
            bool partyFlowActive = _party != null && _party.Flow.Stage != PlanetDiscover.Core.Story.PartyJoinStage.Idle;
            // Vídeo já visto num save antigo, mas o diálogo/modal não concluído: retoma pelo diálogo
            if (!playing && !partyFlowActive && (MeditatingMentorCutsceneRules.ShouldPlayEncounterDialogue(prog)
                || (prog.HasWatchedCutscene(MeditatingMentorCutsceneRules.ValeriusIntroCutsceneId)
                    && !prog.ValeriusKorrRecruited && !prog.ValeriusJoinModalSeen)))
            {
                _valeriusIntroArmed = false;
                StartValeriusEncounterDialogue();
                return true;
            }
            return false;
        }

        private bool _valeriusIntroArmed = true;

        /// <summary>Gatilho do 1º encontro: fade para o preto (só em play) e então o vídeo em tela cheia.</summary>
        public void BeginValeriusIntroWithFade()
        {
            ClearClickMove();
            _valeriusIntroArmed = false;
            if (_promptText != null) _promptText.text = "";
            _nearestInteractable = null;
            _nearestInteractableName = "";
            if (_knightIntro == null || _knightIntro.IsFading) { if (_knightIntro == null) PlayValeriusIntroCutscene(); return; }
            _knightIntro.FadeToBlackThen(PlayValeriusIntroCutscene);
        }

        /// <summary>Vídeo StreamingAssets/Cutscenes/valerius_korr_intro.mp4 em tela cheia; o Completed abre a entrada na party.</summary>
        public void PlayValeriusIntroCutscene()
        {
            if (CutsceneVideoOverlay == null)
                CutsceneVideoOverlay = GetComponent<CutsceneVideoOverlayController>() ?? gameObject.AddComponent<CutsceneVideoOverlayController>();
            if (CutsceneVideoOverlay.IsPlaying) return;
            ClearClickMove();
            _valeriusIntroArmed = false;
            if (_promptText != null) _promptText.text = "";
            _nearestInteractable = null;
            _nearestInteractableName = "";
            _knightIntro?.NotifyVideoStarted();
            CutsceneVideoOverlay.TryPlayStoryCutscene(MeditatingMentorCutsceneRules.ValeriusIntroVideoRelativePath, OnValeriusIntroCompleted);
        }

        private void OnValeriusIntroCompleted(StoryCutsceneOutcome outcome)
        {
            var prog = Session?.Chapter01Trilogy;
            bool join = MeditatingMentorCutsceneRules.ApplyOutcome(prog, outcome);
            _lastValeriusVideoOutcome = outcome;
            ClearClickMove();
            HeroInputLockSeconds = Mathf.Max(HeroInputLockSeconds, 0.15f); // a tecla do pulo não vira ataque/clique no mapa
            ValeriusIntroCompleted?.Invoke(outcome);
            if (!join) { SyncSceneVisualsWithProgress(); return; }
            // Vídeo → (tela preta) Valerius já em pé ao lado do herói, espada de lava na mão → fade → falas → entrada na party
            Action continueScene = () =>
            {
                if (MeditatingMentorCutsceneRules.ShouldPlayEncounterDialogue(Session?.Chapter01Trilogy)) StartValeriusEncounterDialogue();
                else FinishValeriusEncounterScene(false);
            };
            if (_knightIntro != null) _knightIntro.RevealStandingThen(continueScene);
            else continueScene();
        }

        /// <summary>True quando a party (feat/party-join) escuta a entrada: ela é dona do diálogo do encontro.</summary>
        public bool PartyOwnsEncounterDialogue => _party != null && ValeriusPartyJoinRequested != null;

        /// <summary>Diálogo Herói × Valerius em balões sobre as cabeças (falas canônicas do Cap. I).</summary>
        public void StartValeriusEncounterDialogue(bool captureCamera = false)
        {
            // Retomada (vídeo visto num save antigo, falas não): ele levanta e vai para o lado do herói antes das falas
            if (_knightIntro != null && _knightIntro.Sequence.Stage != KnightIntroStage.Dialogue && !_knightIntro.IsFading)
            {
                // mesma encenação do fim do vídeo: escurece, ele aparece em pé ao lado do herói, clareia, falas
                var ki = _knightIntro;
                ki.FadeToBlackThen(() => ki.RevealStandingThen(() => StartValeriusEncounterDialogueNow(captureCamera)), clearAfter: false);
                return;
            }
            StartValeriusEncounterDialogueNow(captureCamera);
        }

        private void StartValeriusEncounterDialogueNow(bool captureCamera)
        {
            // UM diálogo só (decisão de integração party-join × meditating-npc): com o diretor da party na cena, o
            // diálogo em balões fica desligado — o fim da cena dispara ValeriusPartyJoinRequested e o diretor mostra a
            // caixa emoldurada (PartyDialogueBoxPanel) com as mesmas falas canônicas e, em seguida, o modal de entrada.
            if (PartyOwnsEncounterDialogue)
            {
                if (_party != null)
                {
                    Action<PlanetDiscover.Core.Story.PartyJoinStage> markSeen = null;
                    markSeen = stage =>
                    {
                        if (stage == PlanetDiscover.Core.Story.PartyJoinStage.JoinModal ||
                            stage == PlanetDiscover.Core.Story.PartyJoinStage.Following)
                        {
                            Session?.Chapter01Trilogy?.MarkCutsceneWatched(ValeriusEncounterDialogue.DialogueSeenId);
                            PartyCompanionDirector.JoinStageChanged -= markSeen;
                        }
                        else if (stage == PlanetDiscover.Core.Story.PartyJoinStage.Idle)
                        {
                            PartyCompanionDirector.JoinStageChanged -= markSeen;
                        }
                    };
                    PartyCompanionDirector.JoinStageChanged -= markSeen;
                    PartyCompanionDirector.JoinStageChanged += markSeen;
                }
                FinishValeriusEncounterScene(false);
                return;
            }
            if (_balloonDialogue == null) _balloonDialogue = SpeechBalloonDialogueOverlay.Ensure(transform);
            if (_balloonDialogue.IsActive) return;
            ClearClickMove();
            if (_promptText != null) _promptText.text = "";
            _nearestInteractable = null;
            _nearestInteractableName = "";
            FaceHeroTowardValerius();
            string heroName = Session?.Journey != null ? Session.Journey.HeroName : null;
            var lines = ValeriusEncounterDialogue.BuildLines(heroName);
            Camera cam = TacticalCamera != null ? TacticalCamera : Camera.main;
            _balloonDialogue.Begin(lines, ValeriusDialogueHeadAnchor, cam, OnValeriusEncounterDialogueFinished, captureCamera);
        }

        private Vector3? ValeriusDialogueHeadAnchor(EncounterSpeakerRole role)
        {
            Transform actor = role == EncounterSpeakerRole.Mentor ? _meditationHill?.Mentor : _heroActor;
            if (actor == null) return null;
            var anim = actor.GetComponentInChildren<Animator>();
            var head = anim != null && anim.isHuman ? anim.GetBoneTransform(HumanBodyBones.Head) : null;
            if (head != null) return head.position + Vector3.up * (role == EncounterSpeakerRole.Mentor ? 0.42f : 0.38f);
            return actor.position + Vector3.up * (role == EncounterSpeakerRole.Mentor ? 1.6f : 2.1f);
        }

        private void FaceHeroTowardValerius()
        {
            if (_heroActor == null || _meditationHill?.Mentor == null) return;
            Vector3 d = _meditationHill.Mentor.position - _heroActor.position;
            d.y = 0f;
            if (d.sqrMagnitude > 0.01f) _heroActor.rotation = Quaternion.LookRotation(d.normalized, Vector3.up);
        }

        private void OnValeriusEncounterDialogueFinished(bool skipped)
        {
            Session?.Chapter01Trilogy?.MarkCutsceneWatched(ValeriusEncounterDialogue.DialogueSeenId);
            ClearClickMove();
            HeroInputLockSeconds = Mathf.Max(HeroInputLockSeconds, 0.15f);
            FinishValeriusEncounterScene(skipped);
        }

        private void FinishValeriusEncounterScene(bool dialogueSkipped)
        {
            ValeriusEncounterSceneCompleted?.Invoke(this, _lastValeriusVideoOutcome, dialogueSkipped);
            BeginValeriusPartyJoin();
        }

        /// <summary>Abre a entrada de Valerius na party (modal, se houver quem escute; senão recruta direto).</summary>
        public void BeginValeriusPartyJoin()
        {
            var prog = Session?.Chapter01Trilogy;
            if (prog == null || prog.ValeriusKorrRecruited) return;
            if (ValeriusPartyJoinRequested != null)
            {
                ValeriusPartyJoinRequested.Invoke(this);
                return;
            }
            prog.RecruitValeriusKorrAtEastGate();
            Session?.EnsureValeriusKorrInPlayerSquad();
            Session?.SynchronizeChronologicalStoryProgress();
            SyncSceneVisualsWithProgress();
            Session?.NotifyStateChanged();
            ShowToast(!prog.ValeriusLeapOfFaithCompleted
                ? PlanetDiscover.Core.LocalizationCatalog.T(
                    "Valerius Korr juntou-se ao grupo! Execute o Salto da Fé [F] na borda do penhasco.",
                    "Valerius Korr joined the party! Perform the Leap of Faith [F] at the cliff edge.")
                : "Valerius Korr juntou-se ao grupo! Entrada da Caverna (Cenário B) liberada.");
        }

        public void NotifyPartyTutorialClosedForMissionGuide()
        {
            SyncSceneVisualsWithProgress();
            Session?.NotifyStateChanged();
            var prog = Session?.Chapter01Trilogy;
            if (SceneKind == KharDunSceneKind.CenarioA_CrateraDaNave
                && prog != null
                && prog.NeedsValeriusLeapOfFaith
                && !IsPendingReturnToCrashedShip)
            {
                ShowToast(PlanetDiscover.Core.LocalizationCatalog.T(
                    "Missão atualizada: Execute o Salto da Fé [F] na borda do penhasco!",
                    "Mission updated: Perform the Leap of Faith [F] at the cliff edge!"));
            }
        }

        public const float DefaultInteractRadiusMeters = 4.2f;
        /// <summary>
        /// Passagens/portais grandes (ex.: <c>cave_entrance_arch_khardun</c> escalado para ~13,8 m na Zona A)
        /// precisam de raio maior para o prompt [F] Entrar aparecer e responder na boca da caverna antes do collider do arco.
        /// </summary>
        public const float PassageInteractRadiusMeters = 11.5f;

        public static float ResolveInteractRadiusForSocket(string socketName)
        {
            if (socketName == "Socket_CrashedShip") return 13.5f;
            if (socketName == "Socket_EntryStairs_CenarioB") return 7.5f;
            return InteractableVisualGuard.IsPassageName(socketName) ? PassageInteractRadiusMeters : DefaultInteractRadiusMeters;
        }

        private bool IsDecorativeSocketWithoutAction(string n)
        {
            if (n == "Socket_EntryStairs_CenarioB")
                return SceneKind != KharDunSceneKind.CenarioB_CavernaDos4Pilares;
            if (n == "Socket_CrashedShip")
                return !(SceneKind == KharDunSceneKind.CenarioA_CrateraDaNave && IsPendingReturnToCrashedShip);
            return n == "Socket_CrystalBridge"
                || n == "Socket_KorrShelter_CriasEFeridos"
                || n == "Socket_MagmaRift_CrystalDrop"
                || n == "Socket_CollapsingGallery_Korr";
        }

        private void ScanNearestInteractable()
        {
            _nearestInteractable = null;
            _nearestInteractableName = "";
            var socketsRoot = GameObject.Find("06_Gameplay_Sockets_And_Triggers") ?? GameObject.Find("05_Gameplay_Sockets_And_Triggers");

            bool dwarfWaitingByShip = SceneKind == KharDunSceneKind.CenarioA_CrateraDaNave
                && IsPendingReturnToCrashedShip
                && (Session?.CenarioCBossDilemma == null || !Session.CenarioCBossDilemma.KorrCityAbandoned);

            float bestDist = float.MaxValue;
            Vector3 actorPos = _heroActor != null ? _heroActor.position : CameraFocusPoint;
            if (socketsRoot != null)
            {
                foreach (Transform child in socketsRoot.transform)
                {
                    string n = child.name;
                    if (IsNonInteractivePropSocket(n)) continue;
                    if (IsDecorativeSocketWithoutAction(n)) continue;
                    if (IsCombatSocket(n)) continue; // inimigos: combate em tempo real (clique), não há mais "F para lutar"
                    if (n == "Socket_CrashedShip" && dwarfWaitingByShip) continue; // falar deve ser com O Anão, nunca com a nave
                    bool isChestSocket = n.StartsWith("Socket_Chest_", StringComparison.OrdinalIgnoreCase);
                    if (isChestSocket && IsOpenedChestSocket(child, n))
                        continue;
                    // party: some só depois de entrar E ver o modal (save antigo recrutado pelo toast ainda mostra o modal 1×)
                    if (n == PartyCompanionDirector.ValeriusSocketName && IsValeriusJoinDone()) continue;
                    if ((n == "Socket_FloatingCrystal_Pedestal" || n == "Socket_CrystalPedestal")
                        && Session?.Chapter01Trilogy != null && Session.Chapter01Trilogy.CenarioBFloatingCrystalCollected)
                        continue;
                    float radius = ResolveInteractRadiusForSocket(n);
                    Vector3 targetPos = child.position;
                    if (isChestSocket)
                    {
                        var chestCol = child.GetComponent<BoxCollider>();
                        if (chestCol != null && chestCol.enabled)
                            targetPos = chestCol.bounds.center;
                        if (Mathf.Abs(actorPos.y - targetPos.y) > 3.0f) continue;
                    }
                    Vector3 distOrigin = isChestSocket ? actorPos : CameraFocusPoint;
                    float d = Vector3.Distance(new Vector3(distOrigin.x, 0f, distOrigin.z),
                        new Vector3(targetPos.x, 0f, targetPos.z));
                    if (d < radius && d < bestDist)
                    {
                        bestDist = d;
                        _nearestInteractable = child.gameObject;
                        _nearestInteractableName = n;
                    }
                }
            }

            // No retorno ao Cenário A com O Anão salvo, o [F] Falar aponta diretamente para O Anão 3D ao lado da nave!
            if (dwarfWaitingByShip && _cenarioAReturnDwarfActor != null && _cenarioAReturnDwarfActor.gameObject.activeInHierarchy)
            {
                float dDwarf = Vector3.Distance(
                    new Vector3(CameraFocusPoint.x, 0f, CameraFocusPoint.z),
                    new Vector3(_cenarioAReturnDwarfActor.position.x, 0f, _cenarioAReturnDwarfActor.position.z));
                if (dDwarf < 4.5f && dDwarf < bestDist)
                {
                    bestDist = dDwarf;
                    _nearestInteractable = _cenarioAReturnDwarfActor.gameObject;
                    _nearestInteractableName = "Dwarf_ReturnByCrashedShip";
                }
            }

            // Também inclui Super Baús dinâmicos dropados por Chefes (100%) e Generais (1%) no prompt [F]!
            if (_sceneChestController != null)
            {
                foreach (var dynChest in _sceneChestController.GetActiveInteractables())
                {
                    if (dynChest == null || !dynChest.gameObject.activeInHierarchy || !dynChest.CanShowInteractPrompt) continue;
                    var dynCol = dynChest.GetComponent<BoxCollider>();
                    Vector3 chestPos = (dynCol != null && dynCol.enabled) ? dynCol.bounds.center : dynChest.transform.position;
                    if (Mathf.Abs(actorPos.y - chestPos.y) > 3.0f) continue;
                    float d = Vector3.Distance(
                        new Vector3(actorPos.x, 0f, actorPos.z),
                        new Vector3(chestPos.x, 0f, chestPos.z));
                    if (d < 4.6f && d < bestDist)
                    {
                        bestDist = d;
                        _nearestInteractable = dynChest.gameObject;
                        _nearestInteractableName = dynChest.ChestId;
                    }
                }
            }

            // Também inclui drops 3D de monstros no chão (itens 3D + pilhas de moedas SOB) no prompt [F]!
            var lootMgr = WorldLootDropManager.FindForScene(gameObject.scene);
            if (lootMgr != null)
            {
                var nearestLoot = lootMgr.FindNearestCollectible(CameraFocusPoint, WorldLootDropRules.DefaultInteractRadiusMeters);
                if (nearestLoot != null)
                {
                    float d = Vector3.Distance(
                        new Vector3(CameraFocusPoint.x, 0f, CameraFocusPoint.z),
                        new Vector3(nearestLoot.transform.position.x, 0f, nearestLoot.transform.position.z));
                    if (KharDunCaveEntryRules.ShouldLootStealInteractable(
                        SceneKind == KharDunSceneKind.CenarioA_CrateraDaNave,
                        IsPendingReturnToCrashedShip,
                        IsCenarioACaveUnlocked(),
                        _nearestInteractableName,
                        bestDist,
                        d))
                    {
                        bestDist = d;
                        _nearestInteractable = nearestLoot.gameObject;
                        _nearestInteractableName = "WorldLoot:" + nearestLoot.DropUid;
                    }
                }
            }
            // Poleiro do Salto da Fé (borda oeste do Pico de Valerius): só aparece no alto do platô!
            if (SceneKind == KharDunSceneKind.CenarioA_CrateraDaNave && _leapOfFaith != null && _leapOfFaith.Perch != null)
            {
                Vector3 heroCheckPos = _heroActor != null ? _heroActor.position : CameraFocusPoint;
                if (_leapOfFaith.CanInteractFrom(heroCheckPos))
                {
                    Vector3 pp = _leapOfFaith.Perch.transform.position;
                    float dLeap = Vector3.Distance(
                        new Vector3(CameraFocusPoint.x, 0f, CameraFocusPoint.z),
                        new Vector3(pp.x, 0f, pp.z));
                    if (dLeap < bestDist)
                    {
                        bestDist = dLeap;
                        _nearestInteractable = _leapOfFaith.Perch.gameObject;
                        _nearestInteractableName = LeapOfFaithPerchInteractable.PerchObjectName;
                    }
                }
            }

            _nearestFrontierShrine = null;
            if (SceneKind == KharDunSceneKind.CenarioA_CrateraDaNave
                && _nearestInteractable == null
                && _openFrontierExtension != null
                && _openFrontierExtension.HabitatDirector != null)
            {
                Vector3 heroCheckPos = _heroActor != null ? _heroActor.position : CameraFocusPoint;
                _nearestFrontierShrine = _openFrontierExtension.HabitatDirector.FindNearestShrine(heroCheckPos, 5.2f);
                if (_nearestFrontierShrine != null)
                {
                    _nearestInteractable = _nearestFrontierShrine.gameObject;
                    _nearestInteractableName = "FrontierShrine:" + _nearestFrontierShrine.ShrineId;
                }
            }

            // TRAVA: prompt "[F] ..." sem modelo 3D embaixo = erro alto no console (1× por objeto; só editor/dev build)
            if (_nearestInteractable != null)
                InteractableVisualGuard.VerifyRuntime(_nearestInteractable, "prompt [F] em " + SceneKind);

            // Auto-Checkpoint + Save Game completo automático ao PASSAR perto de qualquer Checkpoint (usa posição real do herói!)
            if (socketsRoot != null)
            {
                Vector3 heroBodyPos = _heroActor != null ? _heroActor.position : CameraFocusPoint;
                foreach (Transform child in socketsRoot.transform)
                {
                    string cpName = child.name;
                    if (!cpName.StartsWith("Socket_Checkpoint_", StringComparison.Ordinal)) continue;
                    float distCp = Vector2.Distance(
                        new Vector2(heroBodyPos.x, heroBodyPos.z),
                        new Vector2(child.position.x, child.position.z));
                    if (distCp <= CheckpointAutoTriggerRadiusMeters)
                    {
                        var dilemma = Session?.CenarioCBossDilemma;
                        bool suppressBossEntrySave = cpName == "Socket_Checkpoint_BossEntry"
                            && dilemma != null
                            && (dilemma.EvacuationCountdownActive || dilemma.IsCavernCollapsing);
                        if (!suppressBossEntrySave && _autoSavedCheckpointsInRange.Add(cpName))
                        {
                            // Dispara a entrada do boss ANTES do save genérico para gravar boss_colosso
                            // em BossBuffWarningShownIds também no slot/snapshot do checkpoint (sem toast duplo).
                            if (SceneKind == KharDunSceneKind.CenarioC_CidadeDoKoorEColosso
                                && cpName == "Socket_Checkpoint_BossEntry"
                                && !_bossEntryTriggered)
                            {
                                _worldCombat?.ReviveDownedPartyAtCheckpoint(isCampOrShip: false);
                                EngageBossEntry(showToast: false);
                            }
                            ActivateAndAutoSaveCheckpoint(child, openSaveSlotsModal: false);
                        }
                    }
                    else if (distCp >= CheckpointRearmRadiusMeters)
                    {
                        _autoSavedCheckpointsInRange.Remove(cpName);
                    }
                }
            }

            // Auto-Checkpoint automático ao cruzar Socket_Checkpoint_BossEntry no Cenário C!
            if (SceneKind == KharDunSceneKind.CenarioC_CidadeDoKoorEColosso && !_bossEntryTriggered &&
                _nearestInteractableName == "Socket_Checkpoint_BossEntry")
            {
                NotifyBossEngaged();
            }

            if (_promptText != null)
                _promptText.text = BuildHudTipBarText();

            TickWorldInteractPrompt();
        }

        private string BuildHudTipBarText()
        {
            string camL = DesktopInputRouter.GetGlyphLabel(DesktopActionGlyph.CameraLeft);
            string camR = DesktopInputRouter.GetGlyphLabel(DesktopActionGlyph.CameraRight);
            string saveG = DesktopInputRouter.GetGlyphLabel(DesktopActionGlyph.QuickSaveMenu);
            if (DesktopInputRouter.IsUsingGamepad)
                return $"Analógico Esq: Mover  |  {camL}/{camR}: Girar Câmera  |  Analógico Dir: Zoom  |  {saveG}: 4 Slots de Save";
            string skills = GameInputBindings.KeycapOf(GameInputAction.Skill1) + "–" + GameInputBindings.KeycapOf(GameInputAction.Skill4);
            string potion = GameInputBindings.KeycapOf(GameInputAction.Potion);
            string move = GameInputBindings.KeycapOf(GameInputAction.MoveForward)
                + GameInputBindings.KeycapOf(GameInputAction.MoveLeft)
                + GameInputBindings.KeycapOf(GameInputAction.MoveBack)
                + GameInputBindings.KeycapOf(GameInputAction.MoveRight);
            string swapTip = (Session?.PlayerSquad != null && Session.PlayerSquad.Count > 1)
                ? "  |  TAB: Trocar Herói"
                : "";
            return $"Clique: Mover/Atacar  |  {skills} / Botão Dir.: Habilidades  |  {potion}: Poção  |  {move}  |  {camL}/{camR}: Câmera{swapTip}  |  {saveG}: Save";
        }

        /// <summary>Prompt acima do objeto; no baú, acima da tampa (o baú agora tem ~1,9 m).</summary>
        private static Vector3 ResolveInteractPromptAnchor(Transform target)
        {
            var lootDrop = target.GetComponent<WorldLootDrop3D>();
            if (lootDrop != null)
                return lootDrop.GetPromptAnchorWorldPosition();

            Vector3 p = target.position + Vector3.up * WorldInteractPromptView.WorldHeightOffset;
            if (target.GetComponent<TreasureChestInteractable3D>() != null)
            {
                var box = target.GetComponent<BoxCollider>();
                if (box != null && box.enabled)
                    p.y = Mathf.Max(p.y, box.bounds.max.y + 0.3f);
            }
            return p;
        }

        private Action<WorldLootDrop3D> _onPickLootDrop;

        private void CollectWorldLootDrop(WorldLootDrop3D drop)
        {
            if (drop == null || Session == null) return;
            var lootMgr = WorldLootDropManager.FindForScene(gameObject.scene);
            if (lootMgr != null && lootMgr.TryCollect(drop, Session, HeroTransform, ShowToast))
                ScanNearestInteractable();
        }

        private void TickWorldInteractPrompt()
        {
            _worldPrompt.Ensure(_hudCanvasRoot, _promptText != null ? _promptText.font : null, TryInteractNearest);
            bool show = WorldInteractPromptLogic.ShouldShow(
                !string.IsNullOrEmpty(_nearestInteractableName) && _nearestInteractable != null,
                true);
            Camera cam = TacticalCamera != null ? TacticalCamera : Camera.main;
            Vector3 world = _nearestInteractable != null
                ? ResolveVisiblePromptAnchor(cam, _nearestInteractable.transform, _nearestInteractableName)
                : Vector3.zero;
            string text = "";
            Color? promptAccent = null;
            if (show)
            {
                var lootDrop = _nearestInteractable.GetComponent<WorldLootDrop3D>();
                if (lootDrop != null)
                {
                    var lang = Session != null ? Session.ActiveLanguage : GameSettingsManager.CurrentLanguage;
                    var lootMgr = WorldLootDropManager.FindForScene(gameObject.scene);
                    if (lootMgr != null)
                    {
                        if (_onPickLootDrop == null)
                            _onPickLootDrop = CollectWorldLootDrop;
                        lootMgr.ConfigureLateralLootPrompt(
                            _worldPrompt,
                            lootDrop,
                            CameraFocusPoint,
                            WorldLootDropRules.DefaultInteractRadiusMeters,
                            lang,
                            _onPickLootDrop);
                        return;
                    }
                    promptAccent = lootDrop.PromptAccentColor;
                    text = WorldInteractPromptView.CurrentInteractText(lootDrop.BuildPromptText(lang), socketIsName: false);
                }
                else if (_nearestInteractableName == "Socket_EntryStairs_CenarioB" && SceneKind == KharDunSceneKind.CenarioB_CavernaDos4Pilares)
                {
                    string exitLabel = IsPendingReturnToCrashedShip
                        ? PlanetDiscover.Core.LocalizationCatalog.T("Voltar para a Cratera da Nave", "Return to Ship Crater")
                        : PlanetDiscover.Core.LocalizationCatalog.T("Sair da Caverna (Cratera da Nave)", "Exit Cave (Ship Crater)");
                    text = WorldInteractPromptView.CurrentInteractText(exitLabel, socketIsName: false);
                }
                else if (_nearestInteractableName == "Socket_EntryPortal_FromCenarioB" && SceneKind == KharDunSceneKind.CenarioC_CidadeDoKoorEColosso)
                {
                    var d = Session?.CenarioCBossDilemma;
                    bool freeExit = d == null || d.Phase == CenarioCBossSequencePhase.NotEntered;
                    string exitLabel = freeExit
                        ? PlanetDiscover.Core.LocalizationCatalog.T("Sair da Caverna (Voltar ao Cenário B)", "Exit Cave (Return to Zone B)")
                        : PlanetDiscover.Core.LocalizationCatalog.T("Voltar para a Caverna (Cenário B)", "Return to Cavern (Zone B)");
                    text = WorldInteractPromptView.CurrentInteractText(exitLabel, socketIsName: false);
                }
                else if (_nearestInteractableName == "Dwarf_ReturnByCrashedShip")
                {
                    promptAccent = new Color(0.98f, 0.78f, 0.30f, 1f);
                    string verb = PlanetDiscover.Core.LocalizationCatalog.T("Falar com O Anão", "Talk to the Dwarf");
                    text = WorldInteractPromptView.CurrentInteractText(verb, socketIsName: false);
                }
                else if (_nearestInteractableName == "Socket_CrashedShip" && IsPendingReturnToCrashedShip)
                {
                    string verb = PlanetDiscover.Core.LocalizationCatalog.T("Embarcar na Nave-Mãe", "Board the Mothership");
                    text = WorldInteractPromptView.CurrentInteractText(verb, socketIsName: false);
                }
                else if (_nearestInteractableName == LeapOfFaithPerchInteractable.PerchObjectName)
                {
                    promptAccent = new Color(1.00f, 0.80f, 0.34f, 1f);
                    string verb = PlanetDiscover.Core.LocalizationCatalog.T("Salto da Fé (Pular)", "Leap of Faith (Jump)");
                    text = WorldInteractPromptView.CurrentInteractText(verb, socketIsName: false);
                }
                else if (_nearestInteractableName.StartsWith("FrontierShrine:", StringComparison.Ordinal) && _nearestFrontierShrine != null)
                {
                    promptAccent = new Color(0.42f, 0.88f, 1.00f, 1f);
                    string shrineTitle = _nearestFrontierShrine.GetTitle((Session != null ? Session.ActiveLanguage : GameSettingsManager.CurrentLanguage) == PlanetDiscover.Core.GameLanguage.EN);
                    text = WorldInteractPromptView.CurrentInteractText(shrineTitle, socketIsName: false);
                }
                else
                {
                    text = WorldInteractPromptView.CurrentInteractText(_nearestInteractableName, socketIsName: true);
                }
            }
            _worldPrompt.SetDockMode(WorldPromptDockMode.WorldProjected);
            _worldPrompt.SetAccentOverride(promptAccent);
            _worldPrompt.Tick(cam, world, text, show, Time.unscaledDeltaTime);
        }

        private void StartValeriusLeapOfFaith()
        {
            if (_leapOfFaith == null || _leapOfFaith.IsLeaping || _heroActor == null) return;
            if (_heroAnim != null && _heroAnim.IsDead) return;
            if (IsAnyNonPartyModalOpen) return;

            ClearClickMove();
            _worldCombat?.ExitEngagedCombat();
            _heroJumpOffsetY = 0f;
            _heroJumpVelocityY = 0f;

            var activeLeader = Session?.PlayerSquad != null && Session.PlayerSquad.Count > 0 ? Session.PlayerSquad[0] : null;
            bool isFemale = activeLeader != null && CharacterIdlePersonalityCatalog.IsFemaleCharacterId(activeLeader.UnitId);
            if (!isFemale && (activeLeader == null || PartyLeaderSwitchRules.IsProtagonistUnit(activeLeader)))
                isFemale = Session?.Avatar != null ? Session.Avatar.IsFemale : (Session?.Journey != null && Session.Journey.HeroIsFemale);

            Camera cam = TacticalCamera != null ? TacticalCamera : Camera.main;
            _leapOfFaith.BeginLeap(
                _heroActor,
                _heroAnim,
                _heroFootOffsetY,
                isFemale,
                cam,
                pos =>
                {
                    float fallbackY = IsWorldPointWalkable(pos, out float gy) ? gy : PlanetDiscover.Core.Navigation.LeapOfFaithRules.DefaultLandingY;
                    return HeroRuntimeSpawnAndLocomotion.SampleGroundY(pos, fallbackY, _heroActor, _partnerActor);
                },
                onComplete: (endPos, endYaw) =>
                {
                    _currentHeroGroundY = endPos.y;
                    CameraFocusPoint = endPos;
                    LastHeroVelocity = Vector3.zero;

                    _targetYawDegrees = _currentYawDegrees = endYaw;
                    _targetPitchDegrees = _currentPitchDegrees = CameraOrbitRules.ClampPitch(CameraDefaultPreset.PitchDegrees);
                    _smartYawOffsetDeg = 0f;
                    _smartPitchLiftDeg = 0f;
                    _collisionDistance = float.NaN;

                    NotifyCompanionsHeroRelocated(CompanionRelocateReason.Teleport);
                    SnapPartnerNearHero();
                    PlaceExtraAllyBesideHero();
                    _petController?.NotifyHeroTeleported();
                    ApplyCameraTransform(immediate: true);
                    var prog = Session?.Chapter01Trilogy;
                    bool firstLeap = prog != null && prog.CompleteValeriusLeapOfFaith();
                    if (prog != null)
                    {
                        SyncSceneVisualsWithProgress();
                        Session?.SynchronizeChronologicalStoryProgress();
                        Session?.NotifyStateChanged();
                    }
                    ScanNearestInteractable();
                    if (firstLeap)
                    {
                        bool valeriusRecruited = prog != null
                            && (prog.ValeriusKorrRecruited || prog.IsPartyMember(PartyCompanionIds.ValeriusKorr));
                        if (valeriusRecruited)
                        {
                            ShowToast(PlanetDiscover.Core.LocalizationCatalog.T(
                                "Salto da Fé concluído! Agora siga até a Entrada da Caverna com Valerius Korr!",
                                "Leap of Faith complete! Now head to the Cave Entrance with Valerius Korr!"));
                        }
                        else
                        {
                            ShowToast(PlanetDiscover.Core.LocalizationCatalog.T(
                                "Salto da Fé concluído!",
                                "Leap of Faith complete!"));
                        }
                    }
                });
        }

        private void TryInteractNearest()
        {
            if (Session == null) return;

            if (_nearestInteractableName == LeapOfFaithPerchInteractable.PerchObjectName)
            {
                StartValeriusLeapOfFaith();
                return;
            }

            if (_nearestInteractableName != null
                && _nearestInteractableName.StartsWith("FrontierShrine:", StringComparison.Ordinal)
                && _nearestFrontierShrine != null)
            {
                _openFrontierExtension?.HabitatDirector?.TryReadShrine(_nearestFrontierShrine, out _);
                return;
            }

            if (_nearestInteractable != null)
            {
                var lootDrop = _nearestInteractable.GetComponent<WorldLootDrop3D>();
                if (lootDrop != null)
                {
                    var lootMgr = WorldLootDropManager.FindForScene(gameObject.scene);
                    if (lootMgr != null)
                    {
                        if (lootMgr.TryCollect(lootDrop, Session, HeroTransform, ShowToast))
                            ScanNearestInteractable();
                    }
                    return;
                }
            }

            if (string.IsNullOrEmpty(_nearestInteractableName))
            {
                // Fallback defensivo: caso o item tenha caído no mesmo frame após ScanNearestInteractable()
                var fallbackMgr = WorldLootDropManager.FindForScene(gameObject.scene);
                if (fallbackMgr != null && fallbackMgr.TryCollectNearest(CameraFocusPoint, HeroTransform, Session, ShowToast))
                    ScanNearestInteractable();
                return;
            }

            string n = _nearestInteractableName;

            var prog = Session.Chapter01Trilogy;

            if (IsCampRestSocket(n))
            {
                _worldCombat?.ReviveDownedPartyAtCheckpoint(isCampOrShip: true);    // parceiro caído levanta (cheio)
                _lastSafeSocketName = n; // dormir grava o ponto de rewind: a morte volta para este acampamento
                var rest = Session.RestAtCampOrShip("Acampamento de Khar-Dûn", n);
                if (!rest.Ok)
                {
                    TriggerKharDunSurvivalGameOver(rest.Message);
                    return;
                }
                ShowToast(rest.Message);
                NotifyLowHpHintsRestedAtBase();
                PlanetDiscover.Presentation.Audio.SfxBus.RaiseRest("Acampamento de Khar-Dûn"); // SFX
                TryBeginDreamFromCamp(n); // t541u: dormir leva ao Mundo dos Sonhos
                return;
            }

            if (n.StartsWith("Socket_Checkpoint_"))
            {
                ActivateAndAutoSaveCheckpoint(_nearestInteractable != null ? _nearestInteractable.transform : null, openSaveSlotsModal: true);
                return;
            }
            if (n.StartsWith("Socket_Chest_", StringComparison.OrdinalIgnoreCase)
                || n.StartsWith("super_chest_", StringComparison.OrdinalIgnoreCase)
                || n.StartsWith("chest_", StringComparison.OrdinalIgnoreCase))
            {
                var chestComp = _nearestInteractable != null
                    ? _nearestInteractable.GetComponent<TreasureChestInteractable3D>()
                    : (_sceneChestController != null ? _sceneChestController.GetInteractable(n) : null);
                TriggerKharDunChestInteractiveOpen(n, chestComp);
                return;
            }
            if (n == "Socket_Personagem_Leste")
            {
                if (prog.ValeriusKorrRecruited)
                {
                    // Save antigo recrutado pelo toast: ainda mostra diálogo (se não visto) + modal 1×.
                    if (_party != null && _party.ContinueAfterExternalCutscene()) return;
                    ShowToast("Valerius Korr já está no grupo.");
                    return;
                }
                if (!prog.HasWatchedCutscene(MeditatingMentorCutsceneRules.ValeriusIntroCutsceneId)) BeginValeriusIntroWithFade();
                else if (MeditatingMentorCutsceneRules.ShouldPlayEncounterDialogue(prog)) StartValeriusEncounterDialogue();
                else FinishValeriusEncounterScene(false);
                return;
            }
            if (n == "Dwarf_ReturnByCrashedShip" && SceneKind == KharDunSceneKind.CenarioA_CrateraDaNave && IsPendingReturnToCrashedShip)
            {
                TriggerCrashedShipReturnSequence();
                return;
            }
            if (n == "Socket_CrashedShip" && SceneKind == KharDunSceneKind.CenarioA_CrateraDaNave && IsPendingReturnToCrashedShip)
            {
                bool dwarfWaiting = Session?.CenarioCBossDilemma == null || !Session.CenarioCBossDilemma.KorrCityAbandoned;
                if (dwarfWaiting)
                {
                    ShowToast(PlanetDiscover.Core.LocalizationCatalog.T(
                        "Fale com O Anão ao lado da nave para consertá-la!",
                        "Talk to the Dwarf beside the ship to repair it!"));
                    return;
                }
                TriggerCrashedShipReturnSequence();
                return;
            }
            if (n == "Socket_EntryStairs_CenarioB" && SceneKind == KharDunSceneKind.CenarioB_CavernaDos4Pilares)
            {
                ReturnFromCenarioBToCenarioA();
                return;
            }
            if (KharDunCaveEntryRules.IsCaveEntranceSocketName(n))
            {
                TryEnterCenarioBFromCenarioA(showLockedToast: true);
                return;
            }
            if (n == "Socket_FloorInscriptionTablet" || n == "Socket_FloorInscription_Tablet")
            {
                prog.InspectCenarioBTablet();
                Session.SynchronizeChronologicalStoryProgress();
                SyncSceneVisualsWithProgress();
                Session.NotifyStateChanged();
                ShowToast("Ative na ordem para desbloquear o caminho: 1º NE [C] → 2º SE [◇] → 3º NW [^^] → 4º SW [C*]!");
                _pillarPuzzle?.OpenTabletInscription();
                return;
            }
            int pillarIdx = KharDunPillarPuzzleData.PillarIndexOfSocket(n);
            if (pillarIdx >= 0 && _pillarPuzzle != null)
            {
                _pillarPuzzle.Interact(pillarIdx); // modal "Qual você quer ativar?"
                return;
            }
            if (pillarIdx >= 0 || n.StartsWith("Socket_Pillar_"))
            {
                int idx = pillarIdx >= 0 ? pillarIdx : (n.EndsWith("NE") ? 0 : (n.EndsWith("SE") ? 1 : (n.EndsWith("NW") ? 2 : 3)));
                int face = prog.RotateCenarioBPillar(idx);
                bool solved = prog.VerifyCenarioBPillars(out bool ambush);
                if (solved && Session.MainStory != null && Session.MainStory.CurrentChapterIndex == 1)
                    Session.MainStory.ChapterPuzzleSolved = true;
                Session.SynchronizeChronologicalStoryProgress();
                if (solved)
                    Session.SyncMainStoryChapterOnline();
                SyncSceneVisualsWithProgress();
                Session.NotifyStateChanged();
                ShowToast(solved
                    ? "ENIGMA RESOLVIDO! A Ponte de Cristal se materializou sobre o Precipício!"
                    : $"Pilar {idx + 1} girado para face {(CavernPillarSymbol)face}. {(ambush ? "Ajuste os demais pilares!" : "")}");
                return;
            }
            if (n == "Socket_FloatingCrystal_Pedestal" || n == "Socket_CrystalPedestal")
            {
                if (prog.CollectCenarioBFloatingCrystal())
                {
                    Session.RecordCenarioBFloatingCrystalCollected();
                    ActivateCenarioBHiddenPortalAfterCrystalPickup();
                    SyncSceneVisualsWithProgress();
                    bool en = Session != null && Session.ActiveLanguage == PlanetDiscover.Core.GameLanguage.EN;
                    ShowToast(PlanetDiscover.Core.Combat.GenesisRootsSkill.FormatUnlockToast(
                        en, PlanetDiscover.Presentation.Input.GameInputBindings.KeycapOf(PlanetDiscover.Presentation.Input.GameInputAction.GenesisRoots)));
                    PlayCenarioBCrystalGreenCutscene();
                }
                else ShowToast("Resolva os 4 Pilares para materializar a Ponte de Cristal primeiro!");
                return;
            }
            if (n == "Trigger_ToCenarioC" || n == "Socket_HiddenPortal_West" || n == "Socket_Portal_ToCenarioC")
            {
                if (IsPendingReturnToCrashedShip)
                {
                    ShowToast(PlanetDiscover.Core.LocalizationCatalog.T(
                        "A Cidade do Koor desabou! Cruze a Ponte de Cristal até a escada leste para voltar à Nave Acidentada!",
                        "Koor City collapsed! Cross the Crystal Bridge to the east stairs to return to the Crashed Ship!"));
                    return;
                }
                if (!prog.CenarioBHiddenPortalActive && prog.CenarioBFloatingCrystalCollected)
                    prog.CenarioBHiddenPortalActive = true;
                if (prog.EnterCenarioC())
                {
                    Session.SynchronizeChronologicalStoryProgress();
                    Session.NotifyStateChanged();
                    TryEnterNextCenario();
                }
                else ShowToast("O Portal Oculto só abre depois que você coletar o Cristal Flutuante!");
                return;
            }
            if (n == "Socket_NPC_DwarfMerchant")
            {
                if (Session?.CenarioCBossDilemma != null && Session.CenarioCBossDilemma.AwaitingDwarfEvacuationTalk)
                {
                    StartDwarfEvacuationGratitudeDialogue();
                    return;
                }
                OpenDwarfShopPanel();
                return;
            }
            if (n == "Socket_EntryPortal_FromCenarioB")
            {
                var dilemma = Session.CenarioCBossDilemma;
                if (dilemma == null || dilemma.Phase == CenarioCBossSequencePhase.NotEntered)
                {
                    ReturnFromCenarioCToCenarioB();
                    return;
                }
                if (dilemma.Phase == CenarioCBossSequencePhase.DecisionResolved)
                {
                    if (dilemma.AwaitingDwarfEvacuationTalk)
                    {
                        ShowToast("Você escolheu salvar a Vila de Koor! Corra até a cidade e fale com O Anão primeiro — siga o minimapa!");
                        return;
                    }
                    CompleteCenarioCEscapeToReturnJourney();
                }
                else
                {
                    ShowToast("A caverna está em colapso! Resolva o encontro do Colosso Subterrâneo para escapar.");
                }
                return;
            }
            if (n == "Socket_CollapsingGallery_Korr")
            {
                if (Session.CenarioCBossDilemma != null &&
                    Session.CenarioCBossDilemma.Phase == CenarioCBossSequencePhase.CavernCollapsingToDoor)
                {
                    OpenCenarioCDoorDilemma();
                    return;
                }
                if (Session.CenarioCBossDilemma != null && Session.CenarioCBossDilemma.DirectExitSealed)
                {
                    ShowToast("A saída da frente desabou! Corra de volta pela caverna — siga o caminho no minimapa!");
                    return;
                }
                if (Session.CenarioCBossDilemma != null &&
                    Session.CenarioCBossDilemma.Phase == CenarioCBossSequencePhase.DecisionResolved)
                {
                    CompleteCenarioCEscapeToReturnJourney();
                }
                else
                {
                    ShowToast("Galeria instável ao sul da câmara do Boss.");
                }
                return;
            }
            // Encontros, Generais e o Boss agora são combatidos em TEMPO REAL no mapa (KharDunWorldCombatController).
        }

        private bool HandleMouseChestClick()
        {
            var mouse = UnityEngine.InputSystem.Mouse.current;
            if (mouse == null || !mouse.leftButton.wasPressedThisFrame) return false;
            if (UIInputBlocker.IsWorldPointerBlocked) return false; // clique em botão/HUD/modal não abre baú atrás
            if (PlanetDiscover.Presentation.UI.VitalCrystalHintOverlay.IsPointerOverInteractive()) return false;
            Camera cam = TacticalCamera != null ? TacticalCamera : Camera.main;
            if (cam == null) return false;

            // Clique direto em item 3D ou pilha de SOB caída no chão
            var lootMgr = WorldLootDropManager.FindForScene(gameObject.scene);
            if (lootMgr != null && lootMgr.TryHandleMouseClick(cam, mouse.position.ReadValue(), CameraFocusPoint, HeroTransform, Session, ShowToast))
                return true;

            Ray ray = cam.ScreenPointToRay(mouse.position.ReadValue());
            if (Physics.Raycast(ray, out RaycastHit hit, 140f, SolidWorldPropColliders.GroundPickLayerMask, QueryTriggerInteraction.Ignore))
            {
                var chest = hit.collider.GetComponentInParent<TreasureChestInteractable3D>();
                if (chest != null && !chest.IsOpened && !chest.IsOpeningAnimationPlaying)
                {
                    Vector3 heroPos = _heroActor != null ? _heroActor.position : CameraFocusPoint;
                    Vector3 chestTarget = hit.collider.bounds.center;
                    if (Vector3.Distance(heroPos, chestTarget) <= 6.5f && Mathf.Abs(heroPos.y - chestTarget.y) <= 3.0f)
                    {
                        TriggerKharDunChestInteractiveOpen(chest.ChestId, chest);
                        return true;
                    }
                }

                // Clique direto no Checkpoint 3D: salva e abre os 4 slots se o jogador quiser gerenciar!
                Transform hitTr = hit.collider.transform;
                for (Transform t = hitTr; t != null; t = t.parent)
                {
                    if (t.name.StartsWith("Socket_Checkpoint_", StringComparison.Ordinal) ||
                        t.GetComponent<CheckpointMonolithVisual>() != null)
                    {
                        Transform cpSock = t.name.StartsWith("Socket_Checkpoint_", StringComparison.Ordinal)
                            ? t
                            : t.parent;
                        if (cpSock != null)
                        {
                            float distCp = Vector2.Distance(
                                new Vector2(CameraFocusPoint.x, CameraFocusPoint.z),
                                new Vector2(cpSock.position.x, cpSock.position.z));
                            if (distCp <= 8.5f)
                            {
                                ActivateAndAutoSaveCheckpoint(cpSock, openSaveSlotsModal: true);
                                return true;
                            }
                        }
                        break;
                    }
                }
            }

            // Clique direto no arco da entrada da caverna, ou n'O Anão / Nave Acidentada durante o retorno (Cenário A)
            if (SceneKind == KharDunSceneKind.CenarioA_CrateraDaNave &&
                Physics.Raycast(ray, out RaycastHit archHit, 140f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Collide))
            {
                Transform ht = archHit.collider != null ? archHit.collider.transform : null;
                bool isReturnDwarfHit = false;
                bool isShipHit = false;
                for (Transform t = ht; t != null; t = t.parent)
                {
                    string tn = t.name;
                    if (tn == "Dwarf_ReturnByCrashedShip")
                    {
                        isReturnDwarfHit = true;
                        break;
                    }
                    if (tn == "Socket_CrashedShip" || tn.IndexOf("crashed_ship", StringComparison.OrdinalIgnoreCase) >= 0)
                    {
                        isShipHit = true;
                        break;
                    }
                }
                bool dwarfWaiting = Session?.CenarioCBossDilemma == null || !Session.CenarioCBossDilemma.KorrCityAbandoned;
                if (isReturnDwarfHit && IsPendingReturnToCrashedShip && dwarfWaiting && _cenarioAReturnDwarfActor != null)
                {
                    float distXZ = Vector2.Distance(
                        new Vector2(CameraFocusPoint.x, CameraFocusPoint.z),
                        new Vector2(_cenarioAReturnDwarfActor.position.x, _cenarioAReturnDwarfActor.position.z));
                    if (distXZ <= 5.5f)
                    {
                        _nearestInteractable = _cenarioAReturnDwarfActor.gameObject;
                        _nearestInteractableName = "Dwarf_ReturnByCrashedShip";
                        TryInteractNearest();
                        return true;
                    }
                }
                else if (isShipHit && IsPendingReturnToCrashedShip)
                {
                    if (dwarfWaiting)
                    {
                        ShowToast(PlanetDiscover.Core.LocalizationCatalog.T(
                            "Fale com O Anão ao lado da nave para consertá-la!",
                            "Talk to the Dwarf beside the ship to repair it!"));
                        return true;
                    }
                    Transform shipSock = FindSocket("Socket_CrashedShip");
                    if (shipSock != null)
                    {
                        float distXZ = Vector2.Distance(
                            new Vector2(CameraFocusPoint.x, CameraFocusPoint.z),
                            new Vector2(shipSock.position.x, shipSock.position.z));
                        if (distXZ <= ResolveInteractRadiusForSocket("Socket_CrashedShip") + 3.0f)
                        {
                            _nearestInteractable = shipSock.gameObject;
                            _nearestInteractableName = "Socket_CrashedShip";
                            TryInteractNearest();
                            return true;
                        }
                    }
                }
            }
            if (TryHandleCenarioACaveClick(ray)) return true;

            // Clique direto no Cristal Verde Flutuante ou na Porta/Portal Oculto no Cenário B
            if (SceneKind == KharDunSceneKind.CenarioB_CavernaDos4Pilares &&
                Physics.Raycast(ray, out RaycastHit cenBHit, 140f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Collide))
            {
                Transform ht = cenBHit.collider != null ? cenBHit.collider.transform : null;
                bool isCrystalHit = false;
                bool isPortalDoorHit = false;
                bool isReturnStairsHit = false;
                for (Transform t = ht; t != null; t = t.parent)
                {
                    string tn = t.name;
                    if (tn == "Socket_EntryStairs_CenarioB"
                        || tn == "cave_entrance_arch_exit_b"
                        || tn == CaveEntranceNeonGlowController.DaylightRootName
                        || tn.IndexOf("EntryStairs", StringComparison.OrdinalIgnoreCase) >= 0
                        || tn.IndexOf("entry_stairs", StringComparison.OrdinalIgnoreCase) >= 0
                        || tn.IndexOf("CaveEntranceNeonGlow", StringComparison.OrdinalIgnoreCase) >= 0)
                    {
                        isReturnStairsHit = true;
                        break;
                    }
                    if (tn == "Socket_FloatingCrystal_Pedestal" || tn == "Socket_CrystalPedestal"
                        || tn.IndexOf("cristal_destino_01", StringComparison.OrdinalIgnoreCase) >= 0
                        || tn.IndexOf("prop_crystal_pedestal", StringComparison.OrdinalIgnoreCase) >= 0)
                    {
                        isCrystalHit = true;
                        break;
                    }
                    if (tn == "Socket_HiddenPortal_West" || tn == "Socket_Portal_ToCenarioC" || tn == "Trigger_ToCenarioC"
                        || tn == "CaveDoorSeal_HiddenPortal"
                        || tn.IndexOf("cave_entrance", StringComparison.OrdinalIgnoreCase) >= 0)
                    {
                        isPortalDoorHit = true;
                        break;
                    }
                }

                // Também aceita clique direto no arco de madeira/pedra encostado na escada de saída da caverna
                if (!isReturnStairsHit && !isCrystalHit && !isPortalDoorHit)
                {
                    Transform stairsCheck = FindSocket("Socket_EntryStairs_CenarioB");
                    if (stairsCheck != null &&
                        Vector2.Distance(new Vector2(cenBHit.point.x, cenBHit.point.z),
                            new Vector2(stairsCheck.position.x, stairsCheck.position.z)) <= 4.2f)
                    {
                        isReturnStairsHit = true;
                    }
                }

                if (isReturnStairsHit)
                {
                    Transform stairsSock = FindSocket("Socket_EntryStairs_CenarioB");
                    if (stairsSock != null)
                    {
                        float distXZ = Vector2.Distance(
                            new Vector2(CameraFocusPoint.x, CameraFocusPoint.z),
                            new Vector2(stairsSock.position.x, stairsSock.position.z));
                        if (distXZ <= ResolveInteractRadiusForSocket("Socket_EntryStairs_CenarioB") + 2.5f)
                        {
                            _nearestInteractable = stairsSock.gameObject;
                            _nearestInteractableName = "Socket_EntryStairs_CenarioB";
                            TryInteractNearest();
                            return true;
                        }
                    }
                }
                else if (isCrystalHit)
                {
                    Transform crystalSock = FindSocket("Socket_FloatingCrystal_Pedestal") ?? FindSocket("Socket_CrystalPedestal");
                    if (crystalSock != null)
                    {
                        float distXZ = Vector2.Distance(
                            new Vector2(CameraFocusPoint.x, CameraFocusPoint.z),
                            new Vector2(crystalSock.position.x, crystalSock.position.z));
                        if (distXZ <= 8.5f)
                        {
                            _nearestInteractable = crystalSock.gameObject;
                            _nearestInteractableName = "Socket_FloatingCrystal_Pedestal";
                            TryInteractNearest();
                            return true;
                        }
                    }
                }
                else if (isPortalDoorHit)
                {
                    Transform portalSock = FindSocket("Socket_HiddenPortal_West")
                                           ?? FindSocket("Socket_Portal_ToCenarioC")
                                           ?? FindSocket("Trigger_ToCenarioC");
                    if (portalSock != null)
                    {
                        float distXZ = Vector2.Distance(
                            new Vector2(CameraFocusPoint.x, CameraFocusPoint.z),
                            new Vector2(portalSock.position.x, portalSock.position.z));
                        if (distXZ <= PassageInteractRadiusMeters + 1.5f)
                        {
                            _nearestInteractable = portalSock.gameObject;
                            _nearestInteractableName = portalSock.name;
                            TryInteractNearest();
                            return true;
                        }
                    }
                }
            }
            return false;
        }

        // ===================== API usada pelo KharDunWorldCombatController =====================
        public GameObject GetSocketsRoot() =>
            GameObject.Find("06_Gameplay_Sockets_And_Triggers") ?? GameObject.Find("05_Gameplay_Sockets_And_Triggers");

        public Transform FindSocket(string socketName)
        {
            var root = GetSocketsRoot();
            if (root != null)
            {
                var t = root.transform.Find(socketName);
                if (t != null) return t;
            }
            var go = GameObject.Find(socketName);
            return go != null ? go.transform : null;
        }

        public bool IsEnemySocketDefeated(string socketName) => IsSocketDefeated(socketName);

        /// <summary>Comuns e Generais sempre nascem no load, mesmo com a 1ª derrota gravada em IsEnemySocketDefeated.</summary>
        public bool ShouldSpawnEnemyOnMapLoad(string socketName) => EnemyRespawnRules.AlwaysSpawnOnMapLoad(socketName);

        public bool IsHeroOrPartner(Transform t) => IsPartyActorTransform(t);

        public bool IsPartyActorTransform(Transform t) =>
            t != null && ((_heroActor != null && (t == _heroActor || t.IsChildOf(_heroActor))) ||
                          (_partnerActor != null && (t == _partnerActor || t.IsChildOf(_partnerActor))) ||
                          (_extraAllyActor != null && (t == _extraAllyActor || t.IsChildOf(_extraAllyActor))));

        public bool IsColossoAlreadyDefeated
        {
            get
            {
                var d = Session?.CenarioCBossDilemma;
                if (d == null) return false;
                return d.Phase == CenarioCBossSequencePhase.PlayingTremorVideo ||
                       d.Phase == CenarioCBossSequencePhase.CavernCollapsingToDoor ||
                       d.Phase == CenarioCBossSequencePhase.SlowMoDecisionActive ||
                       d.Phase == CenarioCBossSequencePhase.DecisionResolved;
            }
        }

        /// <summary>Espécie, nome, nível e rank do inimigo de um socket (nível escalado por profundidade no grid ou pela posição de mundo).</summary>
        public void ResolveSocketEnemy(string socketName, out string speciesId, out string displayName, out int level, out MonsterCombatRank rank)
        {
            bool isMini = socketName.StartsWith("Socket_MiniBoss_") || socketName.StartsWith("Socket_General_");
            int gridLevel = 0;
            if (_gridA != null) { var d = _gridA.Sockets.Find(x => x.Name == socketName); if (d != null) gridLevel = d.SuggestedEnemyLevel; }
            if (_gridC != null) { var d = _gridC.Sockets.Find(x => x.Name == socketName); if (d != null) gridLevel = d.SuggestedEnemyLevel; }
            if (gridLevel <= 0 && !string.IsNullOrEmpty(socketName))
            {
                var socketsRoot = GetSocketsRoot();
                var sockTf = socketsRoot != null ? socketsRoot.transform.Find(socketName) : null;
                if (sockTf != null)
                {
                    Vector3 wp = sockTf.position;
                    if (SceneKind == KharDunSceneKind.CenarioA_CrateraDaNave)
                        gridLevel = MapDepthLevelRules.ComputeKharDunCenarioALevelFromWorld(wp.x, wp.z, isMini);
                    else if (SceneKind == KharDunSceneKind.CenarioC_CidadeDoKoorEColosso)
                        gridLevel = MapDepthLevelRules.ComputeKharDunCenarioCLevelFromWorld(wp.x, wp.z, isMini, isBoss: false);
                }
            }
            if (string.Equals(socketName, StrategicMiniBossCatalog.QuarryHydraSocketName, StringComparison.OrdinalIgnoreCase))
            {
                speciesId = StrategicMiniBossCatalog.IdHydraGeneral;
                displayName = "General Hidra-Dragão de 3 Cabeças";
                level = gridLevel > 0 ? gridLevel : MapDepthLevelRules.CenarioAGeneralDragonLevel;
                rank = MonsterCombatRank.General;
                return;
            }
            if (isMini)
            {
                string suggestedAsset = ResolveSocketAssetId(socketName);
                bool isCrystalBeetleAlpha = KharDunCrabRules.IsCrystalBeetleAlphaSocketOrSpecies(socketName)
                                            || KharDunCrabRules.IsCrystalBeetleName(suggestedAsset);
                bool isScarab = !isCrystalBeetleAlpha && (string.Equals(socketName, KharDunCrabRules.ScarabGeneralSocketName, StringComparison.OrdinalIgnoreCase)
                                || KharDunCrabRules.IsScarabGeneralName(suggestedAsset));
                if (isCrystalBeetleAlpha)
                {
                    speciesId = KharDunCrabRules.CrystalBeetleAlphaSpeciesId;
                    displayName = $"{KharDunCrabRules.CrystalBeetleAlphaDisplayName} (MINI-CHEFE)";
                    level = gridLevel > 0
                        ? gridLevel
                        : (KharDunCenarioCGridData.MaxNormalEnemyLevel + KharDunCrabRules.CrystalBeetleMiniBossLevelBonus);
                }
                else if (isScarab)
                {
                    speciesId = KharDunCrabRules.ScarabGeneralSpeciesId;
                    displayName = KharDunCrabRules.ScarabGeneralDisplayName;
                    level = gridLevel > 0 ? gridLevel : Mathf.Max(2, MaxEnemyLevel);
                }
                else
                {
                    speciesId = SceneKind == KharDunSceneKind.CenarioC_CidadeDoKoorEColosso ? "monster_colosso_pedra_general" : "khardun_scout_strong";
                    displayName = ResolveMiniBossDisplayName();
                    level = gridLevel > 0 ? gridLevel : Mathf.Max(2, MaxEnemyLevel);
                }
                rank = MonsterCombatRank.General;
            }
            else if (KharDunCrabRules.IsCrystalBeetleBroodSocketOrSpecies(socketName))
            {
                speciesId = KharDunCrabRules.CrystalBeetleBroodSpeciesId;
                displayName = KharDunCrabRules.CrystalBeetleBroodDisplayName;
                level = gridLevel > 0
                    ? Mathf.Clamp(gridLevel, KharDunCrabRules.CrystalBeetleBroodMinLevel, KharDunCrabRules.CrystalBeetleBroodMaxLevel)
                    : KharDunCrabRules.CrystalBeetleBroodMinLevel;
                rank = MonsterCombatRank.Soldier;
            }
            else
            {
                // Caranguejo de lava (monster_devorador_crosta) tem espécie, nome e drops próprios (antes virava "Batedor").
                speciesId = KharDunCrabRules.ResolveEncounterSpecies(ResolveSocketAssetId(socketName), ResolveEncounterSpecies());
                displayName = ResolveEncounterDisplayName(speciesId);
                level = gridLevel > 0 ? gridLevel : Mathf.Max(1, MinEnemyLevel);
                rank = MonsterCombatRank.Soldier;
            }
        }

        /// <summary>Asset sugerido no grid para o socket (Cenário A/C), ou null.</summary>
        public string ResolveSocketAssetId(string socketName)
        {
            if (_gridC != null) { var d = _gridC.Sockets.Find(x => x.Name == socketName); if (d != null) return d.SuggestedAssetId; }
            if (_gridA != null) { var d = _gridA.Sockets.Find(x => x.Name == socketName); if (d != null) return d.SuggestedEnemyAssetId; }
            return null;
        }

        public void Toast(string msg) => ShowToast(msg);

        public void NotifyBossEngaged() => EngageBossEntry(showToast: true);

        private void EngageBossEntry(bool showToast)
        {
            if (_bossEntryTriggered) return;
            _bossEntryTriggered = true;
            _lastSafeSocketName = "Socket_Checkpoint_BossEntry";
            var res = OnEnterCenarioCBossChamber();
            if (showToast)
                ShowToast(res.Message);
        }

        /// <summary>Herói cruzou o chão da câmara: fecha a barreira (se o Boss ainda está vivo) e garante o auto-save da entrada.</summary>
        public void NotifyBossArenaSealed()
        {
            NotifyBossEngaged();
            if (_arenaLockdown == null) return;
            bool wasSealed = _arenaLockdown.BarrierActive;
            _arenaLockdown.OnPlayerEnteredArena(IsColossoAlreadyDefeated);
            if (_arenaBarrier == null) _arenaBarrier = CenarioCBossArenaBarrierView.Ensure(transform, _nav);
            _arenaBarrier.SetSolid(_arenaLockdown.BarrierActive);
            if (_arenaLockdown.BarrierActive && !wasSealed)
            {
                RelocateCompanionsIntoBossArena();
                HD2DCameraRig.TriggerGlobalMicroShake(0.34f, 0.45f); // cue de entrada: o portão se fecha
            }
        }

        /// <summary>
        /// GANCHO DE MERGE (fix/companion-follow 66e30962): é o ponto único chamado quando a barreira da luta FECHA.
        /// Hoje só aplica <see cref="KeepPartnerInsideBossArena"/>. Ao mergear fix/companion-follow, adicione a linha
        /// <c>NotifyCompanionsHeroRelocated(CompanionRelocateReason.Teleport);</c> ANTES da chamada abaixo (o serviço de escolta
        /// posiciona pet+parceiro atrás do herói; a chamada seguinte garante que o parceiro ficou em chão da câmara e não preso do lado de fora).
        /// </summary>
        private void RelocateCompanionsIntoBossArena()
        {
            NotifyCompanionsHeroRelocated(CompanionRelocateReason.Teleport);
            KeepPartnerInsideBossArena();
        }

        /// <summary>Parceiro que ficou do lado de fora quando a barreira fechou aparece ao lado do herói, dentro da câmara.</summary>
        private void KeepPartnerInsideBossArena()
        {
            if (_partnerActor == null || _heroActor == null || _gridC == null) return;
            Vector3 pp = _partnerActor.position;
            if (KharDunCenarioCGridData.TryWorldToCell(pp.x, pp.z, out int px, out int py) && _gridC.IsBossFightCell(px, py)) return;
            Vector3 h = _heroActor.position;
            for (int ring = 0; ring < 3; ring++)
            for (int a = 0; a < 8; a++)
            {
                float ang = a * 45f * Mathf.Deg2Rad, rad = 1.6f + 0.8f * ring;
                var q = new Vector3(h.x + Mathf.Cos(ang) * rad, _currentHeroGroundY, h.z + Mathf.Sin(ang) * rad);
                if (!KharDunCenarioCGridData.TryWorldToCell(q.x, q.z, out int gx, out int gy) || !_gridC.IsBossFightCell(gx, gy)) continue;
                if (!IsWorldPointStandable(q, out float gridY)) continue;
                float y = HeroRuntimeSpawnAndLocomotion.SampleGroundY(q, gridY, _partnerActor, _heroActor);
                _partnerActor.position = new Vector3(q.x, y + _partnerFootOffsetY, q.z);
                return;
            }
        }

        public void NotifyEnemySocketCleared(string socketName)
        {
            var light = GameObject.Find($"Light_{socketName}");
            if (light != null) light.SetActive(false);
            if (_objectiveText != null && Session?.Chapter01Trilogy != null)
                _objectiveText.text = Session.Chapter01Trilogy.ActiveObjectiveText;
        }

        /// <summary>Derrota no mapa: volta ao último Checkpoint usado (ou ao spawn do cenário).</summary>
        /// <summary>Parceiro levantado (checkpoint): reaparece ao lado do herói em vez de deslizar pelo mapa.</summary>
        /// <summary>Reaplica objetivo/luzes/baús conforme o progresso (após entrar na party).</summary>
        public void RefreshProgressVisuals()
        {
            Session?.SynchronizeChronologicalStoryProgress();
            SyncSceneVisualsWithProgress();
            Session?.NotifyStateChanged();
        }

        private bool IsValeriusJoinDone() =>
            Session?.Chapter01Trilogy != null &&
            Session.Chapter01Trilogy.IsPartyMember(PartyCompanionIds.ValeriusKorr) &&
            Session.Chapter01Trilogy.ValeriusJoinModalSeen;

        /// <summary>Altura do pé do parceiro em relação ao pivô (para aterrar no piso).</summary>
        public float PartnerFootOffsetY => _partnerFootOffsetY;

        /// <summary>
        /// Torna um ator já presente na cena o parceiro ativo (ex.: NPC_ValeriusKorr_Leste no Cenário A após entrar
        /// no grupo). Liga animação de locomoção e o combate do parceiro (PartnerTransform deixa de ser nulo).
        /// </summary>
        public void AdoptPartnerActor(Transform actor, string profileId, bool alreadyConfiguredBySpawn = false)
        {
            if (actor == null || actor == _heroActor || actor == _extraAllyActor || _partnerActor == actor) return;
            DemoteProtagonistPartnerToExtraFollower();
            _partnerActor = actor;
            _ambientHumanoidAnimators.RemoveAll(a => a == null || a.transform == actor || a.transform.IsChildOf(actor));
            if (alreadyConfiguredBySpawn)
            {
                _partnerAnim = actor.GetComponent<HeroAnimationController>();
                _partnerFootOffsetY = HeroRuntimeSpawnAndLocomotion.ComputeFootOffsetY(actor);
            }
            else
            {
                _partnerAnim = HeroRuntimeSpawnAndLocomotion.ConfigureExistingPartnerActor(
                    actor, profileId, _currentHeroGroundY, out _partnerFootOffsetY, _heroActor);
            }
            _partnerWeapon = actor.GetComponent<CharacterWeaponAttachmentController>();
            if (_partnerWeapon == null && CharacterWeaponAttachmentController.IsValeriusProfile(profileId))
                _partnerWeapon = ValeriusKnightIntroDirector.EquipValeriusLavaBlade(actor);
            if (_partnerWeapon != null && CharacterWeaponAttachmentController.IsValeriusProfile(profileId))
                _partnerWeapon.AllowAutoHolster = true;
            HeroRuntimeSpawnAndLocomotion.AuditAndHealActorRenderers(actor, "KharDunPartner:" + (profileId ?? "?"));

            if (Session != null)
            {
                CombatUnitState mapped = null;
                if (!string.IsNullOrEmpty(profileId))
                {
                    if (string.Equals(profileId, PartyCompanionIds.ValeriusLegendaryId, StringComparison.OrdinalIgnoreCase))
                        mapped = FindRosterUnitByIdOrTag("party_valerius", "valerius");
                    else
                        mapped = Session.FindRosterUnit(profileId);
                }
                if (mapped == null && Session.PlayerSquad != null)
                {
                    for (int k = 0; k < Session.PlayerSquad.Count; k++)
                    {
                        if (Session.PlayerSquad[k] != null && !BodyMapContainsUnit(Session.PlayerSquad[k]))
                        {
                            mapped = Session.PlayerSquad[k];
                            break;
                        }
                    }
                }
                if (mapped != null)
                {
                    RegisterPartyBody(_partnerActor, mapped);
                    SyncBodyLifeState(_partnerAnim, mapped, instantToDead: true);
                }
            }
            if (IsPartyBodyMapCompleteAndDistinct())
                RememberPartyBodyActors();
        }

        /// <summary>
        /// O parceiro pode dar um passo de <paramref name="from"/> até <paramref name="to"/>? Mesma regra do herói:
        /// célula andável, desnível ≤ 1 degrau e nenhum prop sólido (WorldObstacle) mais alto que um degrau.
        /// </summary>
        public bool CanPartnerStep(Vector3 from, Vector3 to, out float groundY)
        {
            return CanActorStep(_partnerActor, from, to, out groundY);
        }

        public void SnapPartnerNearHeroIfFar(float meters)
        {
            if (_partnerActor == null || _heroActor == null) return;
            Vector3 a = _partnerActor.position, b = _heroActor.position;
            if (new Vector2(a.x - b.x, a.z - b.z).magnitude > meters) SnapPartnerNearHero();
        }

        public void SnapPartnerNearHero()
        {
            if (_partnerActor == null || _heroActor == null) return;
            _fallbackPartnerVy = 0f;
            CompanionEscortService.PlacePartnerBesideHero(
                _heroActor, _partnerActor, _partnerFootOffsetY, IsWorldPointStandable,
                (pos, gridY) => HeroRuntimeSpawnAndLocomotion.SampleGroundY(pos, gridY, _partnerActor, _heroActor));
        }

        /// <summary>True quando o ator de parceiro atual é o protagonista oficial (Kael/Aelira), ainda sem Valerius no grupo.</summary>
        public bool IsPartnerProtagonistActor =>
            _partnerActor != null
            && string.Equals(_partnerActor.name, HeroRuntimeSpawnAndLocomotion.RuntimeProtagonistPartnerName, StringComparison.Ordinal);

        /// <summary>
        /// Garante corpo 3D distinto em cena para Kael/Aelira (permanente, legado ou sazonal) E para qualquer 3º membro
        /// ativo da PT (ex.: Avatar customizado Orion quando o save foi carregado com Kael ou Valerius como líder).
        /// Nunca destrói um corpo cujo UnitId ainda está ativo em PlayerSquad ou ReserveSquad.
        /// </summary>
        private void EnsureProtagonistWorldActor()
        {
            if (_heroActor == null || Session?.PlayerSquad == null || Session.PlayerSquad.Count == 0) return;

            EnsurePartyBodyUnits();
            ReleaseProtagonistWorldActors();

            string heroId = GetKnownUnitIdForBody(_heroActor);
            string partnerId = GetKnownUnitIdForBody(_partnerActor);
            string extraId = GetKnownUnitIdForBody(_extraAllyActor);

            bool valeriusInParty = (Session.Chapter01Trilogy != null
                && Session.Chapter01Trilogy.IsPartyMember(PartyCompanionIds.ValeriusKorr))
                || Session.IsUnitActiveInParty("party_valerius");

            // Sem parceiro de mundo ainda (ex.: Kael/Aelira antes de Valerius, ou dupla [Orion, Kael] / [Kael, Orion]).
            if (_partnerActor == null && !valeriusInParty && Session.PlayerSquad.Count > 1)
            {
                var partnerCandidate = PartyLeaderSwitchRules.ResolveMissingWorldBodyUnit(
                    Session.PlayerSquad, heroId, partnerId, extraId);
                if (partnerCandidate != null
                    && !string.Equals(_failedExtraSpawnUnitId, partnerCandidate.UnitId, StringComparison.OrdinalIgnoreCase))
                {
                    if (SpawnProtagonistActor(partnerCandidate, out var go, out float spawnedFootOffsetY))
                    {
                        AdoptPartnerActor(go.transform, partnerCandidate.UnitId, alreadyConfiguredBySpawn: true);
                        _partnerFootOffsetY = spawnedFootOffsetY;
                        SyncBodyLifeState(_partnerAnim, partnerCandidate, instantToDead: true);
                        SnapPartnerNearHero();
                        _failedExtraSpawnUnitId = null;
                        partnerId = GetKnownUnitIdForBody(_partnerActor);
                    }
                    else
                    {
                        _failedExtraSpawnUnitId = partnerCandidate.UnitId;
                    }
                }
            }

            // Se o acompanhante extra atual está na Reserva e há outro membro ativo sem corpo, substitui pelo ativo.
            if (_extraAllyActor != null && !IsActorActiveInParty(_extraAllyActor))
            {
                var neededForReserve = PartyLeaderSwitchRules.ResolveMissingWorldBodyUnit(
                    Session.PlayerSquad, heroId, partnerId, null);
                if (neededForReserve != null)
                {
                    EnsureExtraWorldBodyForUnit(neededForReserve, replaceExistingExtraIfDifferent: true);
                    return;
                }
            }

            if (_extraAllyActor != null) return;

            var missing = PartyLeaderSwitchRules.ResolveMissingWorldBodyUnit(
                Session.PlayerSquad, heroId, partnerId, extraId);
            if (missing == null) return;
            if (string.Equals(_failedExtraSpawnUnitId, missing.UnitId, StringComparison.OrdinalIgnoreCase)) return;

            EnsureExtraWorldBodyForUnit(missing, replaceExistingExtraIfDifferent: false);
        }

        private bool EnsureExtraWorldBodyForUnit(CombatUnitState targetUnit, bool replaceExistingExtraIfDifferent)
        {
            if (_heroActor == null || targetUnit == null || string.IsNullOrEmpty(targetUnit.UnitId))
                return false;

            if (_extraAllyActor != null)
            {
                if (BodyIsUnit(_extraAllyActor, targetUnit))
                    return true;
                if (!replaceExistingExtraIfDifferent)
                    return false;
                var oldExtra = _extraAllyActor;
                _partyBodyUnits.Remove(oldExtra);
                _partyBodyUnitIds.Remove(oldExtra);
                _extraAllyAnim?.DisposeGraphForBatch();
                _extraAllyActor = null;
                _extraAllyAnim = null;
                _extraAllyWeapon = null;
                _extraAllyFootOffsetY = 0f;
                if (Application.isPlaying) Destroy(oldExtra.gameObject);
                else DestroyImmediate(oldExtra.gameObject);
            }

            if (!SpawnProtagonistActor(targetUnit, out var extraGo, out float extraFoot))
            {
                _failedExtraSpawnUnitId = targetUnit.UnitId;
                return false;
            }

            _failedExtraSpawnUnitId = null;
            _extraAllyActor = extraGo.transform;
            _extraAllyFootOffsetY = extraFoot;
            _extraAllyAnim = _extraAllyActor.GetComponent<HeroAnimationController>();
            _extraAllyWeapon = _extraAllyActor.GetComponent<CharacterWeaponAttachmentController>();
            _extraAllyVy = 0f;
            RegisterPartyBody(_extraAllyActor, targetUnit);
            RememberPartyBodyActors();
            PlaceExtraAllyBesideHero();
            SyncBodyLifeState(_extraAllyAnim, targetUnit, instantToDead: true);
            return true;
        }

        private bool SpawnProtagonistActor(CombatUnitState unit, out GameObject go, out float footOffsetY)
        {
            go = null;
            footOffsetY = 0f;
            if (_heroActor == null || unit == null) return false;
            CompanionEscortRules.ComputeEscortSlot(
                _heroActor.position.x, _heroActor.position.z, _heroActor.forward.x, _heroActor.forward.z,
                out float sx, out float sz);
            Vector3 hint = new Vector3(sx, _currentHeroGroundY, sz);
            HeroRuntimeSpawnAndLocomotion.SnapToNearestWalkable(hint, IsWorldPointStandable, out Vector3 valid, out float gridY);
            bool fallbackFemale = Session?.Avatar != null ? Session.Avatar.IsFemale : (Session?.Journey != null && Session.Journey.HeroIsFemale);
            go = CompanionEscortService.SpawnRuntimeSquadMember(
                unit,
                Session?.Avatar,
                Session?.WeaponEnchants,
                fallbackFemale,
                valid,
                _heroActor.eulerAngles.y,
                _heroActor.parent,
                gridY,
                out footOffsetY,
                _heroActor);
            return go != null;
        }

        /// <summary>O protagonista era o parceiro de mundo e o Valerius vai assumir o slot: ele vira acompanhante extra (continua visível).</summary>
        private void DemoteProtagonistPartnerToExtraFollower()
        {
            if (!IsPartnerProtagonistActor || _extraAllyActor != null) return;
            _extraAllyActor = _partnerActor;
            _extraAllyAnim = _partnerAnim;
            _extraAllyWeapon = _partnerWeapon;
            _extraAllyFootOffsetY = _partnerFootOffsetY;
            _extraAllyVy = 0f;
            _partnerActor = null;
            _partnerAnim = null;
            _partnerWeapon = null;
            _partnerFootOffsetY = 0f;
            RememberPartyBodyActors();
        }

        private void PlaceExtraAllyBesideHero()
        {
            if (_extraAllyActor == null || _heroActor == null) return;
            CompanionEscortRules.ComputeEscortSlot(
                _heroActor.position.x, _heroActor.position.z, _heroActor.forward.x, _heroActor.forward.z,
                out float sx, out float sz);
            // Lado oposto ao do Valerius: espelha o ponto lateral em relação ao herói
            float mx = _heroActor.position.x * 2f - sx, mz = _heroActor.position.z * 2f - sz;
            Vector3 hint = new Vector3(mx, _currentHeroGroundY, mz);
            HeroRuntimeSpawnAndLocomotion.SnapToNearestWalkable(hint, IsWorldPointStandable, out Vector3 valid, out float gridY);
            float y = HeroRuntimeSpawnAndLocomotion.SampleGroundY(valid, gridY, _extraAllyActor, _heroActor);
            _extraAllyActor.position = new Vector3(valid.x, y + _extraAllyFootOffsetY, valid.z);
            Vector3 face = _heroActor.position - _extraAllyActor.position;
            face.y = 0f;
            if (face.sqrMagnitude > 0.0001f)
                _extraAllyActor.rotation = Quaternion.LookRotation(face.normalized, Vector3.up);
            _extraAllyVy = 0f;
        }

        private void ReleaseProtagonistWorldActors()
        {
            bool changed = false;
            if (IsPartnerProtagonistActor && _partnerActor != null)
            {
                string pId = GetKnownUnitIdForBody(_partnerActor);
                if (!PartyLeaderSwitchRules.IsUnitInRoster(pId, Session?.PlayerSquad, Session?.ReserveSquad))
                {
                    var gone = _partnerActor;
                    _partyBodyUnits.Remove(gone);
                    _partyBodyUnitIds.Remove(gone);
                    _partnerActor = null; _partnerAnim = null; _partnerWeapon = null; _partnerFootOffsetY = 0f;
                    if (Application.isPlaying) Destroy(gone.gameObject);
                    else DestroyImmediate(gone.gameObject);
                    changed = true;
                }
            }
            if (_extraAllyActor != null)
            {
                string xId = GetKnownUnitIdForBody(_extraAllyActor);
                if (!string.IsNullOrEmpty(xId) && !PartyLeaderSwitchRules.IsUnitInRoster(xId, Session?.PlayerSquad, Session?.ReserveSquad))
                {
                    var gone = _extraAllyActor;
                    _partyBodyUnits.Remove(gone);
                    _partyBodyUnitIds.Remove(gone);
                    _extraAllyActor = null; _extraAllyAnim = null; _extraAllyWeapon = null; _extraAllyFootOffsetY = 0f;
                    if (Application.isPlaying) Destroy(gone.gameObject);
                    else DestroyImmediate(gone.gameObject);
                    changed = true;
                }
            }
            if (changed) RememberPartyBodyActors();
        }

        /// <summary>
        /// Instancia Valerius quando a cena não tem NPC/placeholder (saída da caverna no Cenário A,
        /// mapas futuros). Já o coloca andável ao lado do herói.
        /// </summary>
        public void SpawnRuntimePartnerBesideHero()
        {
            if (_heroActor == null) return;
            var valUnit = FindRosterUnitByIdOrTag("party_valerius", "valerius");
            if (valUnit != null && HasBodyForUnit(valUnit)) return;
            DemoteProtagonistPartnerToExtraFollower();
            if (_partnerActor != null) return;
            CompanionEscortRules.ComputeEscortSlot(
                _heroActor.position.x, _heroActor.position.z, _heroActor.forward.x, _heroActor.forward.z,
                out float sx, out float sz);
            Vector3 hint = new Vector3(sx, _currentHeroGroundY, sz);
            HeroRuntimeSpawnAndLocomotion.SnapToNearestWalkable(hint, IsWorldPointStandable, out Vector3 valid, out float gridY);
            var go = CompanionEscortService.SpawnRuntimeValerius(
                valid, _heroActor.eulerAngles.y, _heroActor.parent, gridY, out _, _heroActor);
            if (go == null) return;
            AdoptPartnerActor(go.transform, PartyCompanionIds.ValeriusLegendaryId);
            SnapPartnerNearHero();
        }

        /// <summary>
        /// Serviço único: pet + parceiro ao lado do herói após troca de mapa, teleporte, load, cutscene, morte ou prisão no nav.
        /// Merge: fix/dilemma-abandon-exit deve chamar isto depois de mandar o herói à saída da caverna;
        /// fix/boss-arena-no-checkpoint deve chamar ao fechar a barreira (parceiro entra com o herói, não fica preso no grafo).
        /// </summary>
        public void NotifyCompanionsHeroRelocated(CompanionRelocateReason reason = CompanionRelocateReason.Teleport)
        {
            if (_heroActor == null) return;
            EnsurePetController();
            if (CompanionEscortRules.PetFollowsOn(CompanionEscortLocation.Exploration))
            {
                _petController?.NotifyHeroTeleported();
                UpdatePetCompanion(0f);
            }

            bool inParty = Session?.Chapter01Trilogy != null &&
                Session.Chapter01Trilogy.IsPartyMember(PartyCompanionIds.ValeriusKorr);
            if (CompanionEscortRules.ShouldFollow(CompanionEscortLocation.Exploration))
            {
                EnsureProtagonistWorldActor();
                if (IsPartnerProtagonistActor) SnapPartnerNearHero();
                PlaceExtraAllyBesideHero();
            }
            if (!inParty)
            {
                SyncCompanionActorsWithActiveSquad();
                return;
            }
            if (!CompanionEscortRules.ShouldFollow(CompanionEscortLocation.Exploration)) return;

            var valUnit = FindRosterUnitByIdOrTag("party_valerius", "valerius");
            bool valAlreadyHasBody = valUnit != null && HasBodyForUnit(valUnit);
            if (_partnerActor == null && !valAlreadyHasBody)
            {
                var existing = CompanionEscortService.FindExistingPartnerActor(null);
                if (existing != null && existing != _heroActor && existing != _extraAllyActor)
                {
                    CompanionEscortService.ReleaseStationaryPoses(existing);
                    AdoptPartnerActor(existing, PartyCompanionIds.ValeriusLegendaryId);
                }
                else
                {
                    SpawnRuntimePartnerBesideHero();
                }
            }
            else if (_partnerActor != null)
            {
                CompanionEscortService.ReleaseStationaryPoses(_partnerActor);
            }
            SnapPartnerNearHero();
            SyncCompanionActorsWithActiveSquad();
        }

        private bool _sprintNeedsRelease;
        /// <summary>Esquiva em combate consumiu o aperto de Shift/RT: a corrida só volta depois de soltar.</summary>
        public void SuppressSprintUntilRelease() { _sprintNeedsRelease = true; }

        /// <summary>
        /// Teleporte curto do herói (skills de "passo"/blink): só para chão andável, sem obstáculo e no mesmo
        /// nível (desnível ≤ 1 m — nunca sobe/desce penhasco). Câmera segue suave. Retorna false se o destino não serve.
        /// </summary>
        /// <summary>O herói pode ficar em <paramref name="dest"/>? (grid andável, degrau ≤ 1 m, sem prop bloqueando). Mesmas regras do TryBlinkHeroTo, sem mover.</summary>
        public bool CanHeroStandAt(Vector3 dest)
        {
            if (_heroActor == null) return false;
            if (!IsWorldPointWalkable(dest, out float gridY)) return false;
            if (Mathf.Abs(gridY - _currentHeroGroundY) > 1.0f) return false;
            return !HasBlockingObstacleAt(dest, gridY);
        }

        public bool TryBlinkHeroTo(Vector3 dest, Vector3 lookAt)
        {
            if (_heroActor == null) return false;
            dest = ResolveHeroBlinkAroundSolidBodies(CameraFocusPoint, dest);
            if (!IsWorldPointWalkable(dest, out float gridY)) return false;
            if (Mathf.Abs(gridY - _currentHeroGroundY) > 1.0f) return false;
            if (HasBlockingObstacleAt(dest, gridY)) return false;
            ClearClickMove();
            float realY = HeroRuntimeSpawnAndLocomotion.SampleGroundY(new Vector3(dest.x, gridY, dest.z), gridY, _heroActor, _partnerActor, ExplorationMaxStepUpMeters);
            _currentHeroGroundY = realY;
            CameraFocusPoint = new Vector3(dest.x, realY, dest.z);
            _heroActor.position = new Vector3(dest.x, realY + _heroFootOffsetY, dest.z);
            Vector3 look = lookAt - dest; look.y = 0f;
            if (look.sqrMagnitude > 0.0001f) _heroActor.rotation = Quaternion.LookRotation(look.normalized, Vector3.up);
            if (_partnerActor != null)
            {
                float d = CompanionEscortRules.FlatDistance(
                    _heroActor.position.x, _heroActor.position.z, _partnerActor.position.x, _partnerActor.position.z);
                bool hasPath = CompanionEscortService.HasNavigablePath(_nav, _partnerActor.position.x, _partnerActor.position.z,
                    _heroActor.position.x, _heroActor.position.z);
                if (CompanionEscortRules.ShouldSoftTeleport(d, hasPath))
                    NotifyCompanionsHeroRelocated(CompanionRelocateReason.Teleport);
            }
            else
            {
                _petController?.NotifyHeroTeleported();
                UpdatePetCompanion(0f);
            }
            return true;
        }

        /// <summary>
        /// Após o rewind de morte: sincroniza baús/progresso da cena e devolve o herói ao socket gravado no snapshot.
        /// </summary>
        public void ApplyDeathRewindToWorld()
        {
            if (Session != null && !string.IsNullOrEmpty(Session.LastCheckpointSocketName))
                _lastSafeSocketName = Session.LastCheckpointSocketName;
            _bossEntryTriggered = false;
            _arenaLockdown?.OnPlayerDeathOrRewind();
            _arenaBarrier?.SetSolid(false, instant: true);
            ReconcilePartyBodyUnitsWithRoster();
            RealignPartyBodiesToCurrentSquadOrder();
            SyncSceneVisualsWithProgress();
            RespawnHeroAtLastSafePoint(releaseInputLock: false);
            if (_heroActor != null)
                PlanetDiscover.Presentation.UI.WorldOverheadVitalsAndTargetOverlay.RegisterLiveHero(_heroActor);
            BindHeroPotionAura();
            if (Session?.PlayerSquad != null && Session.PlayerSquad.Count > 0)
                RefreshControlledBodyAfterLeaderSwap(Session.PlayerSquad[0]);
            ReviveCompanionBodiesIfAlive();
            GetComponent<EquipmentVisualSyncWatcher>()?.RequestResync();
            _party?.OnPartyLeaderSwapped();
            GetComponent<CompactSceneVitalsAndClassBarHud>()?.Refresh(Session);
            HeroInputLockSeconds = Mathf.Max(HeroInputLockSeconds,
                TimeLoopRewindOverlay.DurationSeconds - TimeLoopRewindOverlay.MidRestoreAtSeconds);
        }

        public void RespawnHeroAtLastSafePoint(bool releaseInputLock = true)
        {
            ClearClickMove();
            if (releaseInputLock) HeroInputLockSeconds = 0f;
            Vector3 dest = ResolveDefaultSpawnPoint();
            if (!string.IsNullOrEmpty(_lastSafeSocketName))
            {
                var s = FindSocket(_lastSafeSocketName);
                if (s != null) dest = s.position;
            }
            HeroRuntimeSpawnAndLocomotion.SnapToNearestWalkable(dest, IsWorldPointStandable, out Vector3 valid, out float gridY);
            float realY = HeroRuntimeSpawnAndLocomotion.SampleGroundY(valid, gridY, _heroActor, _partnerActor);
            _currentHeroGroundY = realY;
            CameraFocusPoint = new Vector3(valid.x, realY, valid.z);
            if (_heroActor != null) _heroActor.position = new Vector3(valid.x, realY + _heroFootOffsetY, valid.z);
            ApplyCameraTransform(immediate: true);
            NotifyCompanionsHeroRelocated(CompanionRelocateReason.DeathRespawn);
        }

        /// <summary>Mouse sobre um interagível (checkpoint, baú, NPC, portal...) — usado pelo cursor contextual.</summary>
        public bool IsPointerOverInteractable(Vector2 screenPos, Camera cam)
        {
            var root = GetSocketsRoot();
            if (root == null || cam == null) return false;
            foreach (Transform child in root.transform)
            {
                string n = child.name;
                if (IsNonInteractivePropSocket(n)) continue;
                if (IsCombatSocket(n)) continue;
                Vector3 sp = cam.WorldToScreenPoint(child.position + Vector3.up * 1.0f);
                if (sp.z <= 0f) continue;
                if ((new Vector2(sp.x, sp.y) - screenPos).sqrMagnitude < 40f * 40f) return true;
            }
            return false;
        }

        // Regras únicas de "quem mostra prompt" (também usadas pela trava de visual 3D: InteractableVisualGuard).
        private static bool IsCombatSocket(string n) => InteractableVisualGuard.IsCombatSocketName(n);

        private static bool IsCampRestSocket(string n) => InteractableVisualGuard.IsCampRestSocketName(n);

        private static bool IsNonInteractivePropSocket(string n) => InteractableVisualGuard.IsNonInteractivePropSocketName(n);

        private bool IsOpenedChestSocket(Transform socket, string socketName)
        {
            var chest = socket != null ? socket.GetComponent<TreasureChestInteractable3D>() : null;
            if (chest != null && !chest.CanShowInteractPrompt) return true;
            if (IsChapter01ChestOpened(socketName))
                return true;
            if (chest != null && Session?.TreasureChests != null && Session.TreasureChests.IsOpened(chest.ChestId))
                return true;
            return false;
        }

        private bool IsChapter01ChestOpened(string chestSocketId)
        {
            var opened = Session?.Chapter01Trilogy?.OpenedChestSocketIds;
            if (opened == null || string.IsNullOrEmpty(chestSocketId)) return false;
            for (int i = 0; i < opened.Count; i++)
            {
                if (string.Equals(opened[i], chestSocketId, StringComparison.OrdinalIgnoreCase))
                    return true;
            }
            return false;
        }

        private static void AccumulateInventoryStackCounts(List<ItemStack> stacks, Dictionary<string, long> counts)
        {
            if (stacks == null || counts == null) return;
            for (int i = 0; i < stacks.Count; i++)
            {
                var s = stacks[i];
                if (s == null || s.Quantity <= 0 || string.IsNullOrEmpty(s.ItemId)) continue;
                counts.TryGetValue(s.ItemId, out long prev);
                counts[s.ItemId] = prev + s.Quantity;
            }
        }

        private static Dictionary<string, long> SnapshotInventoryItemCounts(InventorySystem inventory)
        {
            if (inventory == null) return null;
            var counts = new Dictionary<string, long>(StringComparer.OrdinalIgnoreCase);
            AccumulateInventoryStackCounts(inventory.Stacks, counts);
            // Include FarmStacks so farm items routed outside Stacks (seeds, crops, animal products, fertilizer, feed, medkit) are counted.
            AccumulateInventoryStackCounts(inventory.FarmStacks, counts);
            AccumulateInventoryStackCounts(inventory.HistoricalStacks, counts);
            AccumulateInventoryStackCounts(inventory.OverflowMailbox, counts);
            return counts;
        }

        private static Dictionary<string, int> SnapshotOwnedPetCounts(InventorySystem inventory)
        {
            if (inventory?.OwnedPetIds == null) return null;
            var counts = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
            for (int i = 0; i < inventory.OwnedPetIds.Count; i++)
            {
                string id = inventory.OwnedPetIds[i];
                if (string.IsNullOrEmpty(id)) continue;
                counts.TryGetValue(id, out int prev);
                counts[id] = prev + 1;
            }
            return counts;
        }

        private static void PopulateChestOverflowItems(
            InventorySystem inventory,
            Dictionary<string, long> beforeItemCounts,
            Dictionary<string, int> beforePetCounts,
            TreasureChestOpenResult lootResult)
        {
            if (inventory == null || lootResult == null || lootResult.DroppedItems == null || lootResult.DroppedItems.Count == 0)
                return;
            if (lootResult.OverflowItems != null && lootResult.OverflowItems.Count > 0)
                return;

            var afterItemCounts = SnapshotInventoryItemCounts(inventory);
            var afterPetCounts = SnapshotOwnedPetCounts(inventory);
            var remainingAdded = new Dictionary<string, long>(StringComparer.Ordinal);
            var remainingPetsAdded = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);

            for (int i = 0; i < lootResult.DroppedItems.Count; i++)
            {
                var d = lootResult.DroppedItems[i];
                if (d == null || string.IsNullOrEmpty(d.ItemId) || d.Quantity <= 0) continue;

                long addedForDrop;
                if (InventorySystem.IsPetItem(d.ItemId))
                {
                    if (!remainingPetsAdded.TryGetValue(d.ItemId, out int remPets))
                    {
                        int beforePets = 0;
                        if (beforePetCounts != null)
                            beforePetCounts.TryGetValue(d.ItemId, out beforePets);
                        int afterPets = 0;
                        if (afterPetCounts != null)
                            afterPetCounts.TryGetValue(d.ItemId, out afterPets);
                        remPets = Math.Max(0, afterPets - beforePets);
                    }
                    int consumedPets = Math.Min(d.Quantity, remPets);
                    remainingPetsAdded[d.ItemId] = remPets - consumedPets;
                    addedForDrop = consumedPets;
                }
                else
                {
                    if (!remainingAdded.TryGetValue(d.ItemId, out long remItems))
                    {
                        long beforeQty = 0;
                        if (beforeItemCounts != null)
                            beforeItemCounts.TryGetValue(d.ItemId, out beforeQty);
                        long afterQty = 0;
                        if (afterItemCounts != null)
                            afterItemCounts.TryGetValue(d.ItemId, out afterQty);
                        remItems = Math.Max(0L, afterQty - beforeQty);
                    }
                    long consumed = Math.Min(d.Quantity, remItems);
                    remainingAdded[d.ItemId] = remItems - consumed;
                    addedForDrop = consumed;
                }

                long overflowQty = d.Quantity - addedForDrop;
                if (overflowQty <= 0) continue;

                if (lootResult.OverflowItems == null)
                    lootResult.OverflowItems = new List<RolledDropResult>();
                lootResult.OverflowItems.Add(new RolledDropResult
                {
                    ItemId = d.ItemId,
                    Quantity = overflowQty > int.MaxValue ? int.MaxValue : (int)overflowQty,
                    RarityTier = d.RarityTier
                });
            }
        }

        private bool IsAnyKharDunChestOpening()
        {
            if (_sceneChestController != null && _sceneChestController.IsAnyChestOpeningAnimationPlaying())
                return true;
            var socketsRoot = GameObject.Find("06_Gameplay_Sockets_And_Triggers") ?? GameObject.Find("05_Gameplay_Sockets_And_Triggers");
            if (socketsRoot != null)
            {
                foreach (Transform child in socketsRoot.transform)
                {
                    if (!child.name.StartsWith("Socket_Chest_", StringComparison.OrdinalIgnoreCase)) continue;
                    var ch = child.GetComponent<TreasureChestInteractable3D>();
                    if (ch != null && ch.IsOpeningAnimationPlaying)
                        return true;
                }
            }
            return false;
        }

        private void TriggerKharDunChestInteractiveOpen(string chestId, TreasureChestInteractable3D interactable)
        {
            if (Session == null || string.IsNullOrWhiteSpace(chestId)) return;
            if (IsAnyKharDunChestOpening()) return;
            if ((Session.TreasureChests != null && Session.TreasureChests.IsOpened(chestId))
                || IsChapter01ChestOpened(chestId))
            {
                ShowToast("Este baú já foi aberto anteriormente.");
                return;
            }

            Action onClimax = () =>
            {
                if (Session == null) return;
                var targetInter = interactable != null
                    ? interactable
                    : (_sceneChestController != null ? _sceneChestController.GetInteractable(chestId) : null);
                var chestEnvLight = targetInter != null && targetInter.GlowLight != null
                    ? targetInter.GlowLight.GetComponent<KharDunEnvLight>()
                    : null;

                if ((Session.TreasureChests != null && Session.TreasureChests.IsOpened(chestId))
                    || IsChapter01ChestOpened(chestId))
                {
                    if (chestEnvLight != null) chestEnvLight.enabled = false;
                    SyncSceneVisualsWithProgress();
                    return;
                }

                var pendingNode = Session.TreasureChests?.FindPendingDynamicChest(chestId);
                var inventory = Session.Inventory;
                var beforeItemCounts = SnapshotInventoryItemCounts(inventory);
                var beforePetCounts = SnapshotOwnedPetCounts(inventory);

                var res = Session.TryOpenTreasureChest(chestId, out var lootResult);
                if (!res.Ok || lootResult == null)
                {
                    targetInter?.RevertFailedOpen();
                    if (chestEnvLight != null) chestEnvLight.enabled = true;
                    if (!res.Ok && !string.IsNullOrWhiteSpace(res.Message))
                        ShowToast(res.Message);
                    SyncSceneVisualsWithProgress();
                    return;
                }

                if (string.IsNullOrWhiteSpace(lootResult.SourceEnemyName)
                    && pendingNode != null
                    && !string.IsNullOrWhiteSpace(pendingNode.SourceEnemyName))
                {
                    lootResult.SourceEnemyName = pendingNode.SourceEnemyName;
                }

                PopulateChestOverflowItems(inventory, beforeItemCounts, beforePetCounts, lootResult);

                if (chestId.StartsWith("Socket_Chest_", StringComparison.OrdinalIgnoreCase)
                    && !IsChapter01ChestOpened(chestId))
                    TryOpenChestOnce(chestId);

                if (chestEnvLight != null) chestEnvLight.enabled = false;
                _chestLootModal?.ShowLoot(lootResult);
                LootFeedOverlay.PresentChest(lootResult);
                PlanetDiscover.Presentation.Audio.SfxBus.RaisePickup(); // SFX
                SyncSceneVisualsWithProgress();
            };

            if (interactable != null)
                interactable.TriggerShakeAndGlowOpen(onClimax);
            else if (_sceneChestController != null)
                _sceneChestController.TryStartChestOpenAnimation(chestId, onClimax);
            else
                onClimax();
        }

        private void AwardPartyXp(int xp)
        {
            if (Session?.PlayerSquad == null || xp <= 0) return;
            for (int i = 0; i < Session.PlayerSquad.Count; i++)
            {
                var u = Session.PlayerSquad[i];
                if (u == null) continue;
                ExperienceSystem.AwardExperience(u, xp, 0);
            }
        }

        /// <summary>Devolve a câmera tática ao enquadramento de jogo (fim da câmera de diálogo do encontro).</summary>
        public void SnapTacticalCamera() => ApplyCameraTransform(immediate: true);

        /// <summary>
        /// Aperte [TAB]: o "Espírito da Câmera" sai do personagem atual e entra no próximo membro vivo da Party!
        /// - Troca instantaneamente o controle 3D (herói controlado ↔ aliado IA sem destruir nem teleportar modelos).
        /// - Atualiza na hora o retrato principal no topo, a barra de aliados logo abaixo, HP/MP/EXP e as 8 Habilidades.
        /// - Voa suavemente a câmera + orbe luminoso espiritual + anel de posse no novo personagem.
        /// </summary>
        public bool TrySwitchToNextPartyMember()
        {
            if (Session?.PlayerSquad == null || Session.PlayerSquad.Count < 2)
                return false;
            if (_heroActor == null)
                return false;
            if (IsAnyNonPartyModalOpen || PartyUiInputGate.IsBlocking)
                return false;

            // Garante que todos os membros ativos (até 3, incluindo Kael/Aelira e Orion) tenham corpo 3D distinto antes da troca.
            _failedExtraSpawnUnitId = null;
            EnsureProtagonistWorldActor();
            EnsurePartyBodyUnits();
            if (_partnerActor == null)
                return false;

            var oldPartnerUnitBefore = _partnerActor != null && _partyBodyUnits.TryGetValue(_partnerActor, out var op) ? op : null;
            var savedOrder = CaptureSquadOrder(Session.PlayerSquad, out var savedNeeds);

            if (!PartyLeaderSwitchRules.TryCycleNextAliveLeader(
                Session.PlayerSquad,
                out var prevLeader,
                out var newLeader,
                out int previousIndexOfNewLeader))
            {
                ShowToast(PlanetDiscover.Core.LocalizationCatalog.T(
                    "Nenhum outro membro vivo no grupo para assumir o controle!",
                    "No other alive party member available to control!"));
                return false;
            }

            if (!HasBodyForUnit(newLeader))
            {
                EnsureExtraWorldBodyForUnit(newLeader, replaceExistingExtraIfDifferent: true);
                EnsurePartyBodyUnits();
            }

            Vector3 oldHeroPosBefore = _heroActor.position;
            // 3+ membros com o acompanhante extra (Kael/Aelira/Orion): gira os corpos para que o corpo controlado seja o do novo líder.
            bool bodiesRotated = _extraAllyActor != null && Session.PlayerSquad.Count > 2
                && TryRotatePartyBodiesToLeader(previousIndexOfNewLeader, prevLeader, newLeader);
            if (!ApplyPartyLeaderSwapPresentation(bodiesRotated, newLeader, prevLeader, oldPartnerUnitBefore, oldHeroPosBefore))
            {
                RestoreSquadOrderAndNeeds(Session.PlayerSquad, savedOrder, savedNeeds);
                return false;
            }
            return true;
        }

        private struct PartyBodySlot
        {
            public Transform Actor;
            public HeroAnimationController Anim;
            public CharacterWeaponAttachmentController Weapon;
            public float Foot;
            public CombatUnitState Unit;
        }

        private static bool IsSameUnit(CombatUnitState a, CombatUnitState b)
        {
            if (a == null || b == null) return false;
            if (ReferenceEquals(a, b)) return true;
            return !string.IsNullOrEmpty(a.UnitId)
                && string.Equals(a.UnitId, b.UnitId, StringComparison.OrdinalIgnoreCase);
        }

        private void RegisterPartyBody(Transform actor, CombatUnitState unit)
        {
            if (actor == null || unit == null) return;
            if (!string.IsNullOrEmpty(unit.UnitId))
            {
                List<Transform> dupKeys = null;
                foreach (var kv in _partyBodyUnitIds)
                {
                    if (kv.Key != null && kv.Key != actor && string.Equals(kv.Value, unit.UnitId, StringComparison.OrdinalIgnoreCase))
                    {
                        if (dupKeys == null) dupKeys = new List<Transform>(2);
                        dupKeys.Add(kv.Key);
                    }
                }
                if (dupKeys != null)
                {
                    for (int i = 0; i < dupKeys.Count; i++)
                    {
                        _partyBodyUnitIds.Remove(dupKeys[i]);
                        _partyBodyUnits.Remove(dupKeys[i]);
                    }
                }
                _partyBodyUnitIds[actor] = unit.UnitId;
            }
            _partyBodyUnits[actor] = unit;
        }

        private string InferUnitIdFromActorName(Transform actor)
        {
            if (actor == null) return null;
            string n = actor.name ?? string.Empty;
            if (string.Equals(n, HeroRuntimeSpawnAndLocomotion.RuntimeProtagonistPartnerName, StringComparison.Ordinal))
            {
                var comp = Session?.FindProtagonistCompanion();
                if (comp != null && !string.IsNullOrEmpty(comp.UnitId)) return comp.UnitId;
                if (Session?.PlayerSquad != null)
                {
                    for (int i = 0; i < Session.PlayerSquad.Count; i++)
                    {
                        var u = Session.PlayerSquad[i];
                        if (u != null && PartyLeaderSwitchRules.IsCanonicalAllyUnit(u, out _))
                            return u.UnitId;
                    }
                }
                if (Session?.ReserveSquad != null)
                {
                    for (int i = 0; i < Session.ReserveSquad.Count; i++)
                    {
                        var u = Session.ReserveSquad[i];
                        if (u != null && PartyLeaderSwitchRules.IsCanonicalAllyUnit(u, out _))
                            return u.UnitId;
                    }
                }
                return null;
            }
            if (string.Equals(n, HeroRuntimeSpawnAndLocomotion.RuntimeAvatarPartnerName, StringComparison.Ordinal))
                return PlanetDiscover.Core.Characters.AvatarCustomizationData.AvatarLeaderUnitId;
            for (int i = 0; i < CompanionEscortService.KnownPartnerActorNames.Length; i++)
            {
                if (string.Equals(n, CompanionEscortService.KnownPartnerActorNames[i], StringComparison.Ordinal))
                    return FindRosterUnitByIdOrTag("party_valerius", "valerius")?.UnitId ?? "party_valerius";
            }
            if (n.StartsWith("Runtime_Partner_", StringComparison.Ordinal))
            {
                string suffix = n.Substring("Runtime_Partner_".Length);
                if (!string.IsNullOrWhiteSpace(suffix) && Session?.FindRosterUnit(suffix) != null)
                    return suffix;
            }
            return null;
        }

        private string GetKnownUnitIdForBody(Transform actor)
        {
            if (actor == null) return null;
            if (_partyBodyUnitIds.TryGetValue(actor, out var fixedId) && !string.IsNullOrEmpty(fixedId))
                return fixedId;
            if (_partyBodyUnits.TryGetValue(actor, out var mapped) && mapped != null && !string.IsNullOrEmpty(mapped.UnitId))
                return mapped.UnitId;
            return InferUnitIdFromActorName(actor);
        }

        private bool HasBodyForUnit(CombatUnitState unit)
        {
            if (unit == null || string.IsNullOrEmpty(unit.UnitId)) return false;
            if (_heroActor != null && string.Equals(GetKnownUnitIdForBody(_heroActor), unit.UnitId, StringComparison.OrdinalIgnoreCase))
                return true;
            if (_partnerActor != null && string.Equals(GetKnownUnitIdForBody(_partnerActor), unit.UnitId, StringComparison.OrdinalIgnoreCase))
                return true;
            if (_extraAllyActor != null && string.Equals(GetKnownUnitIdForBody(_extraAllyActor), unit.UnitId, StringComparison.OrdinalIgnoreCase))
                return true;
            return false;
        }

        private string ResolveProfileIdForPartyBody(CombatUnitState unit, string fallbackActiveProfileId)
        {
            if (unit != null)
            {
                bool isMainHero = PartyLeaderSwitchRules.IsProtagonistUnit(unit);
                bool fallbackFemale = Session?.Avatar != null ? Session.Avatar.IsFemale : (Session?.Journey != null && Session.Journey.HeroIsFemale);
                CharacterActionProfileCatalog.ResolveStageModelAndProfileForUnit(
                    unit, Session?.Avatar, isMainHero, fallbackFemale, out _, out string resolvedProfile);
                if (!string.IsNullOrWhiteSpace(resolvedProfile))
                    return resolvedProfile;
            }
            return !string.IsNullOrEmpty(fallbackActiveProfileId)
                ? fallbackActiveProfileId
                : GameSettingsManager.GetActiveHeroProfileId();
        }

        private bool IsPartyBodyMapCompleteAndDistinct()
        {
            if (_partyBodyUnits.Count == 0) return false;
            if (_partyBodyHeroSeen != _heroActor || _partyBodyPartnerSeen != _partnerActor || _partyBodyExtraSeen != _extraAllyActor)
                return false;

            var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            Transform[] actors = { _heroActor, _partnerActor, _extraAllyActor };
            for (int i = 0; i < actors.Length; i++)
            {
                var actor = actors[i];
                if (actor == null) continue;
                if (!_partyBodyUnits.TryGetValue(actor, out var unit) || unit == null)
                    return false;
                if (!string.IsNullOrEmpty(unit.UnitId) && !seen.Add(unit.UnitId))
                    return false;
            }
            return true;
        }

        private bool BodyMapContainsUnit(CombatUnitState candidate)
        {
            if (candidate == null) return false;
            foreach (var kv in _partyBodyUnits)
            {
                if (IsSameUnit(kv.Value, candidate)) return true;
            }
            return false;
        }

        /// <summary>
        /// Atualiza as referências em _partyBodyUnits por UnitId contra o elenco vivo atual (Session.FindRosterUnit).
        /// Essencial após TryRewindToLastCheckpoint / DeserializeFromJson, que substituem todas as instâncias de CombatUnitState.
        /// </summary>
        private void ReconcilePartyBodyUnitsWithRoster()
        {
            if (Session == null) return;
            List<Transform> staleIdKeys = null;
            foreach (var kv in _partyBodyUnitIds)
            {
                if (kv.Key == null)
                {
                    if (staleIdKeys == null) staleIdKeys = new List<Transform>(3);
                    staleIdKeys.Add(kv.Key);
                }
            }
            if (staleIdKeys != null)
            {
                for (int i = 0; i < staleIdKeys.Count; i++)
                    _partyBodyUnitIds.Remove(staleIdKeys[i]);
            }

            if (_partyBodyUnits.Count == 0) return;
            List<Transform> staleKeys = null;
            List<KeyValuePair<Transform, CombatUnitState>> updates = null;
            foreach (var kv in _partyBodyUnits)
            {
                if (kv.Key == null)
                {
                    if (staleKeys == null) staleKeys = new List<Transform>(3);
                    staleKeys.Add(kv.Key);
                    continue;
                }
                if (kv.Value == null || string.IsNullOrEmpty(kv.Value.UnitId)) continue;
                var live = Session.FindRosterUnit(kv.Value.UnitId);
                if (live != null && !ReferenceEquals(live, kv.Value))
                {
                    if (updates == null) updates = new List<KeyValuePair<Transform, CombatUnitState>>(3);
                    updates.Add(new KeyValuePair<Transform, CombatUnitState>(kv.Key, live));
                }
            }
            if (staleKeys != null)
            {
                for (int i = 0; i < staleKeys.Count; i++)
                    _partyBodyUnits.Remove(staleKeys[i]);
            }
            if (updates != null)
            {
                for (int i = 0; i < updates.Count; i++)
                    _partyBodyUnits[updates[i].Key] = updates[i].Value;
            }
        }

        private CombatUnitState ResolveFixedUnitForActor(Transform actor, HashSet<string> claimedIds, Dictionary<Transform, CombatUnitState> prevMap)
        {
            if (actor == null || Session == null) return null;

            if (_partyBodyUnitIds.TryGetValue(actor, out var fixedId) && !string.IsNullOrEmpty(fixedId))
            {
                var fixedLive = Session.FindRosterUnit(fixedId);
                if (fixedLive != null && !claimedIds.Contains(fixedLive.UnitId))
                    return fixedLive;
            }

            if (prevMap != null && prevMap.TryGetValue(actor, out var prev) && prev != null && !string.IsNullOrEmpty(prev.UnitId))
            {
                var livePrev = Session.FindRosterUnit(prev.UnitId) ?? prev;
                if (livePrev != null && !claimedIds.Contains(livePrev.UnitId ?? string.Empty))
                    return livePrev;
            }

            string inferredId = InferUnitIdFromActorName(actor);
            if (!string.IsNullOrEmpty(inferredId))
            {
                var inferred = Session.FindRosterUnit(inferredId);
                if (inferred != null && !claimedIds.Contains(inferred.UnitId))
                    return inferred;
            }
            return null;
        }

        private void EnsurePartyBodyUnits()
        {
            var squad = Session?.PlayerSquad;
            if (squad == null) return;
            if (IsPartyBodyMapCompleteAndDistinct())
            {
                ReconcilePartyBodyUnitsWithRoster();
                return;
            }

            ReconcilePartyBodyUnitsWithRoster();

            // Preserva a identidade física conhecida por Transform para que mover um companheiro para Reserva,
            // carregar save ou apertar TAB NUNCA troque o corpo 3D do Valerius, Orion ou Kael/Aelira!
            var prevMap = new Dictionary<Transform, CombatUnitState>(_partyBodyUnits);
            var claimedIds = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            _partyBodyUnits.Clear();

            // 1º passe: reserva identidades imutáveis/anteriores/por-nome antes de qualquer fallback posicional.
            Transform[] actors = { _heroActor, _partnerActor, _extraAllyActor };
            for (int i = 0; i < actors.Length; i++)
            {
                var actor = actors[i];
                if (actor == null) continue;
                var resolved = ResolveFixedUnitForActor(actor, claimedIds, prevMap);
                if (resolved != null)
                {
                    _partyBodyUnits[actor] = resolved;
                    if (!string.IsNullOrEmpty(resolved.UnitId))
                    {
                        _partyBodyUnitIds[actor] = resolved.UnitId;
                        claimedIds.Add(resolved.UnitId);
                    }
                }
            }

            // 2º passe: apenas para atores ainda sem identidade resolvida.
            if (_heroActor != null && !_partyBodyUnits.ContainsKey(_heroActor))
            {
                CombatUnitState heroU = null;
                if (squad.Count > 0 && squad[0] != null && !claimedIds.Contains(squad[0].UnitId ?? string.Empty))
                    heroU = squad[0];
                else
                {
                    for (int k = 0; k < squad.Count; k++)
                    {
                        if (squad[k] != null && !claimedIds.Contains(squad[k].UnitId ?? string.Empty))
                        { heroU = squad[k]; break; }
                    }
                }
                if (heroU != null)
                {
                    _partyBodyUnits[_heroActor] = heroU;
                    if (!string.IsNullOrEmpty(heroU.UnitId))
                    {
                        _partyBodyUnitIds[_heroActor] = heroU.UnitId;
                        claimedIds.Add(heroU.UnitId);
                    }
                }
            }
            if (_partnerActor != null && !_partyBodyUnits.ContainsKey(_partnerActor))
            {
                CombatUnitState partnerU = null;
                if (IsPartnerProtagonistActor)
                {
                    var comp = Session.FindProtagonistCompanion();
                    if (comp != null && !claimedIds.Contains(comp.UnitId ?? string.Empty)) partnerU = comp;
                }
                else
                {
                    var val = FindRosterUnitByIdOrTag("party_valerius", "valerius");
                    if (val != null && !claimedIds.Contains(val.UnitId ?? string.Empty)) partnerU = val;
                }
                if (partnerU == null)
                {
                    for (int k = 0; k < squad.Count; k++)
                    {
                        if (squad[k] != null && !claimedIds.Contains(squad[k].UnitId ?? string.Empty))
                        { partnerU = squad[k]; break; }
                    }
                }
                if (partnerU != null)
                {
                    _partyBodyUnits[_partnerActor] = partnerU;
                    if (!string.IsNullOrEmpty(partnerU.UnitId))
                    {
                        _partyBodyUnitIds[_partnerActor] = partnerU.UnitId;
                        claimedIds.Add(partnerU.UnitId);
                    }
                }
            }
            if (_extraAllyActor != null && !_partyBodyUnits.ContainsKey(_extraAllyActor))
            {
                CombatUnitState extraU = null;
                var ally = Session.FindProtagonistCompanion();
                if (ally != null && !claimedIds.Contains(ally.UnitId ?? string.Empty))
                    extraU = ally;
                else
                {
                    for (int k = 0; k < squad.Count; k++)
                    {
                        if (squad[k] != null && !claimedIds.Contains(squad[k].UnitId ?? string.Empty))
                        { extraU = squad[k]; break; }
                    }
                }
                if (extraU != null)
                {
                    _partyBodyUnits[_extraAllyActor] = extraU;
                    if (!string.IsNullOrEmpty(extraU.UnitId))
                    {
                        _partyBodyUnitIds[_extraAllyActor] = extraU.UnitId;
                        claimedIds.Add(extraU.UnitId);
                    }
                }
            }
            RememberPartyBodyActors();
        }

        private CombatUnitState FindRosterUnitByIdOrTag(string unitId, string fallbackTag)
        {
            if (Session == null) return null;
            var direct = Session.FindRosterUnit(unitId);
            if (direct != null) return direct;
            if (Session.PlayerSquad != null)
            {
                for (int i = 0; i < Session.PlayerSquad.Count; i++)
                {
                    var u = Session.PlayerSquad[i];
                    if (u != null && ((u.UnitId ?? "").IndexOf(fallbackTag, StringComparison.OrdinalIgnoreCase) >= 0))
                        return u;
                }
            }
            if (Session.ReserveSquad != null)
            {
                for (int i = 0; i < Session.ReserveSquad.Count; i++)
                {
                    var u = Session.ReserveSquad[i];
                    if (u != null && ((u.UnitId ?? "").IndexOf(fallbackTag, StringComparison.OrdinalIgnoreCase) >= 0))
                        return u;
                }
            }
            return null;
        }

        /// <summary>Retorna o CombatUnitState ATIVO em PlayerSquad vinculado a um ator 3D específico (null se estiver na Reserva).</summary>
        public CombatUnitState GetActiveUnitForActor(Transform actor)
        {
            if (actor == null || Session?.PlayerSquad == null) return null;
            EnsurePartyBodyUnits();
            if (_partyBodyUnits.TryGetValue(actor, out var mapped) && mapped != null)
                return Session.IsUnitActiveInParty(mapped.UnitId) ? mapped : null;
            if (actor == _heroActor && Session.PlayerSquad.Count > 0) return Session.PlayerSquad[0];
            if (actor == _partnerActor && Session.PlayerSquad.Count > 1) return Session.PlayerSquad[1];
            return null;
        }

        /// <summary>True somente quando o personagem daquele ator 3D está na Formação Ativa (não na Reserva).</summary>
        public bool IsActorActiveInParty(Transform actor)
        {
            if (actor == null) return false;
            if (Session?.PlayerSquad == null) return true;
            if (actor == _heroActor) return true;
            var u = GetActiveUnitForActor(actor);
            if (u != null) return true;
            // Fallback para testes isolados onde o ator existe mas ainda não entrou no PlayerSquad nem ReserveSquad
            if (_partyBodyUnits.TryGetValue(actor, out var known) && known != null)
                return Session.IsUnitActiveInParty(known.UnitId);
            return Session.PlayerSquad.Count > 1 && (Session.ReserveSquad == null || Session.ReserveSquad.Count == 0);
        }

        private bool _syncingCompanions;

        /// <summary>
        /// Sincroniza a visibilidade 3D de TODOS os companheiros em cena (_partnerActor e _extraAllyActor)
        /// diretamente por UnitId contra PlayerSquad vs ReserveSquad, garantindo que qualquer membro ativo faltando
        /// (ex.: Kael/Aelira ou Orion após voltar da Reserva) receba seu corpo real ao lado do herói.
        /// </summary>
        public void SyncCompanionActorsWithActiveSquad()
        {
            if (Session == null || _syncingCompanions) return;
            _syncingCompanions = true;
            try
            {
                EnsurePartyBodyUnits();
                if (_heroActor != null && _extraAllyActor == null && Session.PlayerSquad != null && Session.PlayerSquad.Count > 1)
                {
                    var missing = PartyLeaderSwitchRules.ResolveMissingWorldBodyUnit(
                        Session.PlayerSquad,
                        GetKnownUnitIdForBody(_heroActor),
                        GetKnownUnitIdForBody(_partnerActor),
                        GetKnownUnitIdForBody(_extraAllyActor));
                    if (missing != null && !string.Equals(_failedExtraSpawnUnitId, missing.UnitId, StringComparison.OrdinalIgnoreCase))
                        EnsureProtagonistWorldActor();
                }

                if (_partnerActor != null)
                {
                    bool shouldBeActive = IsActorActiveInParty(_partnerActor);
                    var go = _partnerActor.gameObject;
                    if (go.activeSelf != shouldBeActive)
                    {
                        go.SetActive(shouldBeActive);
                        if (shouldBeActive)
                        {
                            SnapPartnerNearHero();
                            SyncBodyLifeState(_partnerAnim, GetActiveUnitForActor(_partnerActor), instantToDead: true);
                        }
                    }
                }

                if (_extraAllyActor != null)
                {
                    bool shouldBeActive = IsActorActiveInParty(_extraAllyActor);
                    var go = _extraAllyActor.gameObject;
                    if (go.activeSelf != shouldBeActive)
                    {
                        go.SetActive(shouldBeActive);
                        if (shouldBeActive)
                        {
                            PlaceExtraAllyBesideHero();
                            SyncBodyLifeState(_extraAllyAnim, ExtraAllyUnit, instantToDead: true);
                        }
                    }
                }
            }
            finally
            {
                _syncingCompanions = false;
            }
        }

        private void RememberPartyBodyActors()
        {
            _partyBodyHeroSeen = _heroActor;
            _partyBodyPartnerSeen = _partnerActor;
            _partyBodyExtraSeen = _extraAllyActor;
        }

        /// <summary>Rearranja herói/parceiro/extra para o líder ficar no corpo que já é dele (3+ membros). False = cai na troca simples.</summary>
        private bool TryRotatePartyBodiesToLeader(int previousIndexOfNewLeader, CombatUnitState prevLeader, CombatUnitState newLeader)
        {
            if (previousIndexOfNewLeader < 1 || newLeader == null) return false;
            EnsurePartyBodyUnits();
            var slots = new List<PartyBodySlot>();
            slots.Add(new PartyBodySlot { Actor = _heroActor, Anim = _heroAnim, Weapon = _heroWeapon, Foot = _heroFootOffsetY });
            slots.Add(new PartyBodySlot { Actor = _partnerActor, Anim = _partnerAnim, Weapon = _partnerWeapon, Foot = _partnerFootOffsetY });
            slots.Add(new PartyBodySlot
            {
                Actor = _extraAllyActor, Anim = _extraAllyAnim, Foot = _extraAllyFootOffsetY,
                Weapon = ExtraAllyWeapon
            });
            int heroSlot = -1, partnerSlot = -1;
            var squad = Session.PlayerSquad;
            for (int k = 0; k < slots.Count; k++)
            {
                if (slots[k].Actor == null || !_partyBodyUnits.TryGetValue(slots[k].Actor, out var u)) return false;
                if (IsSameUnit(u, newLeader)) heroSlot = k;
                if (squad.Count > 1 && IsSameUnit(u, squad[1])) partnerSlot = k;
            }
            if (heroSlot < 0) return false;
            if (partnerSlot < 0 || partnerSlot == heroSlot)
            {
                // Grupos com 4–5 membros: squad[1] pode não ter corpo 3D entre os 3 atores em cena.
                // Mantém um slot ocupado diferente de heroSlot para que o novo líder ainda assuma seu próprio corpo.
                partnerSlot = (heroSlot != 1 && slots[1].Actor != null) ? 1 : -1;
                if (partnerSlot < 0)
                {
                    for (int k = 0; k < slots.Count; k++)
                    {
                        if (k != heroSlot && slots[k].Actor != null) { partnerSlot = k; break; }
                    }
                }
                if (partnerSlot < 0 || partnerSlot == heroSlot) return false;
            }
            int extraSlot = 3 - heroSlot - partnerSlot;

            var h = slots[heroSlot]; var p = slots[partnerSlot]; var x = slots[extraSlot];
            _heroActor = h.Actor; _heroAnim = h.Anim; _heroWeapon = h.Weapon ?? h.Actor.GetComponent<CharacterWeaponAttachmentController>(); _heroFootOffsetY = h.Foot;
            _partnerActor = p.Actor; _partnerAnim = p.Anim; _partnerWeapon = p.Weapon ?? p.Actor.GetComponent<CharacterWeaponAttachmentController>(); _partnerFootOffsetY = p.Foot;
            _extraAllyActor = x.Actor; _extraAllyAnim = x.Anim; _extraAllyWeapon = x.Weapon ?? (x.Actor != null ? x.Actor.GetComponent<CharacterWeaponAttachmentController>() : null); _extraAllyFootOffsetY = x.Foot;
            RememberPartyBodyActors();
            return true;
        }

        private struct SquadNeedsSnapshot
        {
            public CombatUnitState Unit;
            public float Hunger;
            public float Thirst;
            public float ShieldHours;
            public float DrainReduction;
            public string SourceName;
            public bool DiedFromNeeds;
            public bool Initialized;
        }

        private static List<CombatUnitState> CaptureSquadOrder(IList<CombatUnitState> squad, out List<SquadNeedsSnapshot> needs)
        {
            var order = new List<CombatUnitState>(squad.Count);
            needs = new List<SquadNeedsSnapshot>(squad.Count);
            for (int i = 0; i < squad.Count; i++)
            {
                var u = squad[i];
                order.Add(u);
                if (u != null)
                {
                    needs.Add(new SquadNeedsSnapshot
                    {
                        Unit = u,
                        Hunger = u.Hunger,
                        Thirst = u.Thirst,
                        ShieldHours = u.HydrationShieldHours,
                        DrainReduction = u.HydrationDrainReduction,
                        SourceName = u.HydrationSourceName,
                        DiedFromNeeds = u.DiedFromStarvationOrDehydration,
                        Initialized = u.SurvivalNeedsInitialized
                    });
                }
            }
            return order;
        }

        private static void RestoreSquadOrderAndNeeds(IList<CombatUnitState> squad, List<CombatUnitState> order, List<SquadNeedsSnapshot> needs)
        {
            if (squad != null && order != null && squad.Count == order.Count)
            {
                for (int i = 0; i < order.Count; i++)
                    squad[i] = order[i];
            }
            if (needs != null)
            {
                for (int i = 0; i < needs.Count; i++)
                {
                    var s = needs[i];
                    if (s.Unit == null) continue;
                    s.Unit.Hunger = s.Hunger;
                    s.Unit.Thirst = s.Thirst;
                    s.Unit.HydrationShieldHours = s.ShieldHours;
                    s.Unit.HydrationDrainReduction = s.DrainReduction;
                    s.Unit.HydrationSourceName = s.SourceName;
                    s.Unit.DiedFromStarvationOrDehydration = s.DiedFromNeeds;
                    s.Unit.SurvivalNeedsInitialized = s.Initialized;
                }
            }
        }

        /// <summary>
        /// Após rewind/load: realinha _heroActor / _partnerActor / _extraAllyActor para coincidirem com a ordem
        /// restaurada de Session.PlayerSquad[0..2] (ex.: checkpoint salvo antes do [TAB]).
        /// </summary>
        private void RealignPartyBodiesToCurrentSquadOrder()
        {
            var squad = Session?.PlayerSquad;
            if (squad == null || squad.Count == 0) return;
            EnsurePartyBodyUnits();
            if (_partyBodyUnits.Count == 0) return;

            var leader = squad[0];
            if (_extraAllyActor != null && squad.Count > 2)
            {
                if (!BodyIsUnit(_heroActor, leader))
                {
                    int idx = -1;
                    for (int k = 1; k < squad.Count; k++)
                        if (IsSameUnit(squad[k], leader)) { idx = k; break; }
                    if (idx < 0) idx = 1;
                    if (TryRotatePartyBodiesToLeader(idx, null, leader))
                        return;
                }
            }

            if (!BodyIsUnit(_heroActor, leader))
            {
                if (BodyIsUnit(_extraAllyActor, leader))
                {
                    SwapHeroWithExtraBody();
                }
                else if (BodyIsUnit(_partnerActor, leader))
                {
                    SwapHeroWithPartnerBody();
                }
            }
            NormalizePartnerAndExtraBodies();
        }

        private void SwapHeroWithPartnerBody()
        {
            var tmpActor = _heroActor;
            _heroActor = _partnerActor;
            _partnerActor = tmpActor;

            var tmpAnim = _heroAnim;
            _heroAnim = _partnerAnim;
            _partnerAnim = tmpAnim;

            var tmpWeapon = _heroWeapon;
            _heroWeapon = _partnerWeapon;
            _partnerWeapon = tmpWeapon;

            float tmpFoot = _heroFootOffsetY;
            _heroFootOffsetY = _partnerFootOffsetY;
            _partnerFootOffsetY = tmpFoot;
            RememberPartyBodyActors();
        }

        /// <summary>
        /// Líder controlado morreu: se ainda há outro membro vivo, o controle passa automaticamente para o próximo vivo
        /// (mesma troca de corpos/armas/HUD/câmera do [TAB]). O corpo do morto fica caído como companheiro.
        /// False = ninguém vivo sobrou (segue o fluxo de derrota/rewind).
        /// </summary>
        public bool TrySwitchControlAfterLeaderDeath()
        {
            var squad = Session?.PlayerSquad;
            if (squad == null || squad.Count < 2 || _heroActor == null) return false;
            var dead = squad[0];
            if (dead == null || (!dead.IsDowned && dead.CurrentHp > 0)) return false;

            _failedExtraSpawnUnitId = null;
            EnsureProtagonistWorldActor();
            EnsurePartyBodyUnits();
            if (_partnerActor == null) return false;

            var oldPartnerUnitBefore = _partnerActor != null && _partyBodyUnits.TryGetValue(_partnerActor, out var op) ? op : null;
            var savedOrder = CaptureSquadOrder(squad, out var savedNeeds);
            if (!PartyLeaderSwitchRules.TryCycleNextAliveLeader(squad, out var prevLeader, out var newLeader, out int previousIndexOfNewLeader))
                return false;

            if (!HasBodyForUnit(newLeader))
            {
                EnsureExtraWorldBodyForUnit(newLeader, replaceExistingExtraIfDifferent: true);
                EnsurePartyBodyUnits();
            }

            Vector3 oldHeroPosBefore = _heroActor.position;
            bool bodiesRotated = _extraAllyActor != null && squad.Count > 2
                && TryRotatePartyBodiesToLeader(previousIndexOfNewLeader, prevLeader, newLeader);
            if (!ApplyPartyLeaderSwapPresentation(bodiesRotated, newLeader, prevLeader, oldPartnerUnitBefore, oldHeroPosBefore))
            {
                RestoreSquadOrderAndNeeds(squad, savedOrder, savedNeeds);
                return false;
            }

            // Garante que o corpo do morto (agora companheiro) fique caído — NUNCA mata o novo líder vivo!
            var deadAnim = BodyAnimatorOf(prevLeader);
            if (deadAnim != null && deadAnim != _heroAnim && !deadAnim.IsDead)
                deadAnim.TriggerDeath(1.4f);
            if (_heroAnim != null && _heroAnim.IsDead && !newLeader.IsDowned && newLeader.CurrentHp > 0)
                _heroAnim.ResetAlive(true);
            return true;
        }

        private HeroAnimationController BodyAnimatorOf(CombatUnitState unit)
        {
            if (unit == null) return null;
            if (_partyBodyUnits.Count > 0)
            {
                if (_partnerActor != null && _partyBodyUnits.TryGetValue(_partnerActor, out var up) && IsSameUnit(up, unit)) return _partnerAnim;
                if (_extraAllyActor != null && _partyBodyUnits.TryGetValue(_extraAllyActor, out var ux) && IsSameUnit(ux, unit)) return _extraAllyAnim;
                if (_heroActor != null && _partyBodyUnits.TryGetValue(_heroActor, out var uh) && IsSameUnit(uh, unit)) return _heroAnim;
                return null;
            }
            if (_heroActor != null && Session?.PlayerSquad != null && Session.PlayerSquad.Count > 0 && IsSameUnit(Session.PlayerSquad[0], unit))
                return _heroAnim;
            if (_partnerActor != null && Session?.PlayerSquad != null && Session.PlayerSquad.Count > 1 && IsSameUnit(Session.PlayerSquad[1], unit))
                return _partnerAnim;
            return null;
        }

        /// <summary>
        /// Garante invariante visual 3D ↔ CombatUnitState para companheiros (parceiro e 3º membro):
        /// caídos (<c>IsDowned || CurrentHp &lt;= 0</c>) ficam deitados no chão; vivos ficam de pé.
        /// </summary>
        public void SyncCompanionBodyLifeStates(bool instantToDead = true)
        {
            var squad = Session?.PlayerSquad;
            if (squad == null) return;
            if (_partnerActor != null && _partnerActor.gameObject.activeSelf)
            {
                var pu = GetActiveUnitForActor(_partnerActor);
                if (pu == null && !_partyBodyUnits.ContainsKey(_partnerActor) && squad.Count > 1)
                    pu = squad[1];
                SyncBodyLifeState(_partnerAnim, pu, instantToDead, SnapPartnerNearHero);
            }
            if (_extraAllyActor != null && _extraAllyActor.gameObject.activeSelf)
            {
                SyncBodyLifeState(_extraAllyAnim, ExtraAllyUnit, instantToDead, PlaceExtraAllyBesideHero);
            }
        }

        private static void SyncBodyLifeState(HeroAnimationController anim, CombatUnitState unit, bool instantToDead, Action onRevived = null)
        {
            if (anim == null || unit == null) return;
            bool shouldBeDead = unit.IsDowned || unit.CurrentHp <= 0;
            if (shouldBeDead)
            {
                if (instantToDead)
                {
                    anim.TriggerDeathInstant();
                }
                else if (!anim.IsDead)
                {
                    var dc = anim.GetLoadedClip(HeroMotionState.Dying);
                    float fall = HeroAnimationController.GetDeathFallClipSeconds(dc != null ? HeroAnimationController.GetResourceNameOfClip(dc) : "");
                    anim.TriggerDeath(Mathf.Clamp(fall / 1.3f, 1f, 2.4f));
                }
            }
            else if (anim.IsDead)
            {
                anim.ResetAlive(true);
                onRevived?.Invoke();
            }
        }

        /// <summary>Checkpoint/runtime: sincroniza corpos caídos e vivos de companheiros (parceiro e 3º membro).</summary>
        public void ReviveCompanionBodiesIfAlive()
        {
            SyncCompanionBodyLifeStates(instantToDead: true);
        }

        /// <summary>
        /// Card do painel IA do Grupo: assume o controle do membro clicado (mesmo efeito do [TAB], direto no escolhido).
        /// Chamado com o painel aberto, então não depende do portão de input da party. Líder atual ou caído = nada.
        /// </summary>
        public bool TrySwitchControlledPartyMember(string memberId)
        {
            var squad = Session?.PlayerSquad;
            if (squad == null || squad.Count < 2 || _heroActor == null)
                return false;
            if (IsAnyNonPartyModalOpen)
                return false;

            CombatUnitState target = null;
            for (int k = 1; k < squad.Count; k++)
            {
                var u = squad[k];
                if (u == null) continue;
                // O card do avatar/protagonista usa MemberId "hero" (PartyCompanionDirector.BuildUnitMemberView).
                bool match = string.Equals(u.UnitId, memberId, StringComparison.OrdinalIgnoreCase)
                    || (string.Equals(memberId, "hero", StringComparison.OrdinalIgnoreCase) && PartyLeaderSwitchRules.IsProtagonistUnit(u));
                if (match) { target = u; break; }
            }
            if (target == null) return false;

            _failedExtraSpawnUnitId = null;
            EnsureProtagonistWorldActor();
            EnsurePartyBodyUnits();
            if (_partnerActor == null)
                return false;

            var oldPartnerUnitBefore = _partnerActor != null && _partyBodyUnits.TryGetValue(_partnerActor, out var op) ? op : null;
            int prevIdx = squad.IndexOf(target);
            Vector3 oldHeroPosBefore = _heroActor.position;
            var savedOrder = CaptureSquadOrder(squad, out var savedNeeds);
            if (!PartyLeaderSwitchRules.TryPromoteAliveLeader(squad, target, out var prevLeader))
                return false;

            if (!HasBodyForUnit(target))
            {
                EnsureExtraWorldBodyForUnit(target, replaceExistingExtraIfDifferent: true);
                EnsurePartyBodyUnits();
            }

            bool bodiesRotated = _extraAllyActor != null && squad.Count > 2
                && TryRotatePartyBodiesToLeader(prevIdx, prevLeader, target);
            if (!ApplyPartyLeaderSwapPresentation(bodiesRotated, target, prevLeader, oldPartnerUnitBefore, oldHeroPosBefore))
            {
                RestoreSquadOrderAndNeeds(squad, savedOrder, savedNeeds);
                return false;
            }
            return true;
        }

        private bool BodyIsUnit(Transform body, CombatUnitState unit)
            => body != null && unit != null && _partyBodyUnits.TryGetValue(body, out var u) && IsSameUnit(u, unit);

        private void SwapHeroWithExtraBody()
        {
            var xWeapon = ExtraAllyWeapon;
            var tA = _heroActor; _heroActor = _extraAllyActor; _extraAllyActor = tA;
            var tN = _heroAnim; _heroAnim = _extraAllyAnim; _extraAllyAnim = tN;
            var tW = _heroWeapon; _heroWeapon = xWeapon; _extraAllyWeapon = tW;
            float tF = _heroFootOffsetY; _heroFootOffsetY = _extraAllyFootOffsetY; _extraAllyFootOffsetY = tF;
            _extraAllyVy = 0f;
            RememberPartyBodyActors();
        }

        /// <summary>O corpo do parceiro deve ser o de squad[1] (IA do parceiro usa PartnerUnit = squad[1]).</summary>
        private void NormalizePartnerAndExtraBodies()
        {
            var squad = Session?.PlayerSquad;
            if (squad == null || squad.Count < 2 || _partnerActor == null || _extraAllyActor == null) return;
            if (BodyIsUnit(_partnerActor, squad[1]) || !BodyIsUnit(_extraAllyActor, squad[1])) return;
            var xWeapon = ExtraAllyWeapon;
            var tA = _partnerActor; _partnerActor = _extraAllyActor; _extraAllyActor = tA;
            var tN = _partnerAnim; _partnerAnim = _extraAllyAnim; _extraAllyAnim = tN;
            var tW = _partnerWeapon; _partnerWeapon = xWeapon; _extraAllyWeapon = tW;
            float tF = _partnerFootOffsetY; _partnerFootOffsetY = _extraAllyFootOffsetY; _extraAllyFootOffsetY = tF;
            RememberPartyBodyActors();
        }

        /// <summary>
        /// Depois da troca de líder: levanta o corpo se ele ainda estava "morto" e reaplica arma/armadura SÓ se o corpo
        /// controlado é do novo líder. Armadura modular só em corpo que já é modular (não adiciona montador em modelo fixo)
        /// e com o gênero do próprio corpo (antes usava o gênero do Avatar em qualquer corpo: peças não encaixavam).
        /// </summary>
        private void RefreshControlledBodyAfterLeaderSwap(CombatUnitState newLeader)
        {
            if (newLeader == null || _heroActor == null) return;
            bool alive = !newLeader.IsDowned && newLeader.CurrentHp > 0;
            if (_heroAnim != null && PartyBodySwapRules.ShouldReviveControlledBody(_heroAnim.IsDead, alive))
                _heroAnim.ResetAlive(true);
            bool hasBodyMap = _partyBodyUnits.Count > 0;
            if (!PartyBodySwapRules.ShouldReapplyLeaderEquipment(hasBodyMap, BodyIsUnit(_heroActor, newLeader)))
            {
                Debug.LogWarning("[PartySwap] corpo controlado não é do novo líder (" + newLeader.Name + "): equipamento mantido.");
                return;
            }
            Session?.SyncSquadWeaponMasteryBonuses();
            if (_heroActor.GetComponent<PlanetDiscover.Presentation.Characters.ModularAvatarEquipmentAssembler>() != null)
                HeroRuntimeSpawnAndLocomotion.SyncModularAvatarEquipment(_heroActor.gameObject, newLeader, ResolveBodyAvatar(newLeader));
            if (_heroWeapon != null && !_heroWeapon.IsShowingLoadoutOf(newLeader))
            {
                string profileId = ResolveProfileIdForPartyBody(newLeader, _heroWeapon.ActiveProfileId);
                _heroWeapon.ApplyLoadoutForUnit(newLeader, profileId, Session?.WeaponEnchants);
            }
            GetComponent<EquipmentVisualSyncWatcher>()?.MarkSynced(newLeader);
        }

        /// <summary>Avatar (gênero/corpo customizado) só vale para o protagonista; outras unidades derivam do próprio preset.</summary>
        private PlanetDiscover.Core.Characters.AvatarCustomizationData ResolveBodyAvatar(CombatUnitState unit)
            => unit != null && PartyLeaderSwitchRules.IsProtagonistUnit(unit) ? Session?.Avatar : null;

        private bool ApplyPartyLeaderSwapPresentation(bool bodiesAlreadyRotated, CombatUnitState newLeader, CombatUnitState prevLeader, CombatUnitState oldPartnerUnitBefore, Vector3 oldHeroPos)
        {
            // Sem rotação dos 3 corpos: traz para o controle o corpo que é do novo líder (pode ser o do acompanhante extra).
            bool hasBodyMap = _partyBodyUnits.Count > 0;
            bool heroBodyIsNew = BodyIsUnit(_heroActor, newLeader);
            bool partnerBodyIsNew = BodyIsUnit(_partnerActor, newLeader);
            bool extraBodyIsNew = BodyIsUnit(_extraAllyActor, newLeader);
            if (!PartyBodySwapRules.CanCompleteControlledSwap(bodiesAlreadyRotated, hasBodyMap, heroBodyIsNew, partnerBodyIsNew, extraBodyIsNew))
            {
                Debug.LogWarning($"[PartySwap] Nenhum corpo 3D corresponde ao novo líder ({newLeader?.Name ?? "?"}, id={newLeader?.UnitId ?? "?"}): troca cancelada para evitar dessincronia HUD↔corpo.");
                return false;
            }

            bool swapWithExtra = !bodiesAlreadyRotated && _extraAllyActor != null && PartyBodySwapRules.ChooseBodyForNewLeader(
                hasBodyMap, partnerBodyIsNew, extraBodyIsNew) == PartyBodySwapRules.BodyToControl.ExtraBody;
            bool swapWithPartner = !bodiesAlreadyRotated && !swapWithExtra && PartyBodySwapRules.ShouldSwapSimpleTwoBodyPair(
                hasBodyMap, partnerBodyIsNew, heroBodyIsNew);

            Vector3 newHeroPos = bodiesAlreadyRotated
                ? _heroActor.position
                : (swapWithExtra ? _extraAllyActor.position : (swapWithPartner && _partnerActor != null ? _partnerActor.position : _heroActor.position));

            // NOTA CRÍTICA: _partyBodyUnits é indexado por Transform (corpo físico 3D) -> CombatUnitState.
            // Trocar os campos _heroActor ↔ _partnerActor NÃO troca qual personagem habita cada Transform!
            if (swapWithExtra)
            {
                SwapHeroWithExtraBody();
                NormalizePartnerAndExtraBodies();
            }
            else if (swapWithPartner)
            {
                SwapHeroWithPartnerBody();
            }
            else if (!bodiesAlreadyRotated)
            {
                RememberPartyBodyActors();
            }

            // Atualiza foco e piso real para o novo personagem controlado (zera pulo pendente do corpo anterior)
            _heroJumpOffsetY = 0f;
            _heroJumpVelocityY = 0f;
            float gridY = IsWorldPointWalkable(newHeroPos, out float sampledGridY)
                ? sampledGridY
                : (newHeroPos.y - _heroFootOffsetY);
            float realGroundY = HeroRuntimeSpawnAndLocomotion.SampleGroundY(newHeroPos, gridY, _heroActor, _partnerActor);
            _currentHeroGroundY = realGroundY;
            CameraFocusPoint = new Vector3(newHeroPos.x, realGroundY, newHeroPos.z);

            ClearClickMove();
            HeroInputLockSeconds = 0f;
            if (_heroActor != null)
                PlanetDiscover.Presentation.UI.WorldOverheadVitalsAndTargetOverlay.RegisterLiveHero(_heroActor);
            BindHeroPotionAura();
            RefreshControlledBodyAfterLeaderSwap(newLeader);
            HeroRuntimeSpawnAndLocomotion.AuditAndHealActorRenderers(_heroActor, "KharDunHeroSwap:" + (newLeader?.UnitId ?? "?"));

            // Notifica combate (com o contexto exato de quem virou parceiro/líder), diretor da party e HUD compacto no mesmo frame
            var squadAfter = Session?.PlayerSquad;
            bool prevLeaderBecamePartner = squadAfter != null && squadAfter.Count > 1 && IsSameUnit(squadAfter[1], prevLeader);
            bool prevPartnerBecameLeader = oldPartnerUnitBefore != null && IsSameUnit(oldPartnerUnitBefore, newLeader);
            _worldCombat?.OnPartyLeaderSwapped(prevLeaderBecamePartner, prevPartnerBecameLeader);
            _party?.OnPartyLeaderSwapped();
            var compactHud = GetComponent<CompactSceneVitalsAndClassBarHud>();
            compactHud?.Refresh(Session);

            // Dispara o voo do "Espírito da Câmera" do personagem anterior até o novo personagem
            BeginCameraSpiritTransferVfx(oldHeroPos, CameraFocusPoint);

            string targetName = newLeader != null && !string.IsNullOrWhiteSpace(newLeader.Name)
                ? newLeader.Name
                : (prevLeader != null ? prevLeader.Name : "Herói");
            ShowToast(PlanetDiscover.Core.LocalizationCatalog.T(
                $"Controle assumido: {targetName}",
                $"Now controlling: {targetName}"));
            return true;
        }

        private void BeginCameraSpiritTransferVfx(Vector3 oldHeroWorldPos, Vector3 newFocusPoint)
        {
            _cameraSpiritFromPos = _cameraVisualFocusInitialized ? _cameraVisualFocusPoint : oldHeroWorldPos;
            _cameraVisualFocusInitialized = true;
            _cameraSpiritGlideT = 0f;
            _cameraSpiritArrivalTriggered = false;

            if (!Application.isPlaying) return;

            EnsureCameraSpiritOrb();
            if (_cameraSpiritOrbGo != null)
            {
                Vector3 startChest = oldHeroWorldPos + Vector3.up * 1.25f;
                _cameraSpiritOrbGo.transform.position = startChest;
                _cameraSpiritOrbGo.SetActive(true);
                if (_cameraSpiritOrbTrail != null)
                {
                    _cameraSpiritOrbTrail.Clear();
                    _cameraSpiritOrbTrail.emitting = true;
                }
            }
        }

        private void EnsureCameraSpiritOrb()
        {
            if (_cameraSpiritOrbGo != null) return;
            _cameraSpiritOrbGo = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            _cameraSpiritOrbGo.name = "CameraSpiritTransferOrb";
            var col = _cameraSpiritOrbGo.GetComponent<Collider>();
            if (col != null) Destroy(col);
            _cameraSpiritOrbGo.transform.localScale = Vector3.one * 0.34f;

            var rend = _cameraSpiritOrbGo.GetComponent<Renderer>();
            if (rend != null)
            {
                var shader = Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("Sprites/Default") ?? Shader.Find("Unlit/Color");
                var mat = new Material(shader);
                var spiritColor = new Color(0.45f, 0.96f, 1.0f, 0.92f);
                if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", spiritColor);
                if (mat.HasProperty("_Color")) mat.SetColor("_Color", spiritColor);
                rend.sharedMaterial = mat;
                rend.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                rend.receiveShadows = false;
            }

            var light = _cameraSpiritOrbGo.AddComponent<Light>();
            light.type = LightType.Point;
            light.color = new Color(0.42f, 0.92f, 1.0f);
            light.intensity = 5.5f;
            light.range = 6.5f;
            light.shadows = LightShadows.None;

            _cameraSpiritOrbTrail = _cameraSpiritOrbGo.AddComponent<TrailRenderer>();
            _cameraSpiritOrbTrail.time = 0.32f;
            _cameraSpiritOrbTrail.minVertexDistance = 0.08f;
            _cameraSpiritOrbTrail.startWidth = 0.28f;
            _cameraSpiritOrbTrail.endWidth = 0.02f;
            _cameraSpiritOrbTrail.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            _cameraSpiritOrbTrail.receiveShadows = false;
            var trailShader = Shader.Find("Sprites/Default") ?? Shader.Find("Universal Render Pipeline/Unlit");
            var trailMat = new Material(trailShader);
            _cameraSpiritOrbTrail.sharedMaterial = trailMat;
            var grad = new Gradient();
            grad.SetKeys(
                new[]
                {
                    new GradientColorKey(new Color(0.82f, 0.98f, 1f), 0f),
                    new GradientColorKey(new Color(0.28f, 0.85f, 1f), 0.55f),
                    new GradientColorKey(new Color(1f, 0.84f, 0.42f), 1f)
                },
                new[]
                {
                    new GradientAlphaKey(0.95f, 0f),
                    new GradientAlphaKey(0.55f, 0.6f),
                    new GradientAlphaKey(0f, 1f)
                });
            _cameraSpiritOrbTrail.colorGradient = grad;
            _cameraSpiritOrbGo.SetActive(false);
        }

        private void TriggerPossessionArrivalRing(Vector3 targetPos)
        {
            if (!Application.isPlaying) return;
            if (_cameraSpiritRingGo == null)
            {
                _cameraSpiritRingGo = new GameObject("CameraSpiritPossessionRing");
                _cameraSpiritRingLine = _cameraSpiritRingGo.AddComponent<LineRenderer>();
                _cameraSpiritRingLine.useWorldSpace = true;
                _cameraSpiritRingLine.loop = true;
                _cameraSpiritRingLine.positionCount = 36;
                _cameraSpiritRingLine.startWidth = 0.14f;
                _cameraSpiritRingLine.endWidth = 0.14f;
                _cameraSpiritRingLine.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                _cameraSpiritRingLine.receiveShadows = false;
                var sh = Shader.Find("Sprites/Default") ?? Shader.Find("Universal Render Pipeline/Unlit");
                _cameraSpiritRingLine.sharedMaterial = new Material(sh);
            }
            _cameraSpiritRingGo.SetActive(true);
            _cameraSpiritRingTimer = PartyLeaderSwitchRules.PossessionArrivalRingDurationSeconds;
            UpdatePossessionArrivalRingGeometry(targetPos, 0f);
        }

        private void UpdatePossessionArrivalRingGeometry(Vector3 center, float normalizedProgress)
        {
            if (_cameraSpiritRingLine == null) return;
            float radius = Mathf.Lerp(0.55f, 2.25f, normalizedProgress);
            float y = center.y + 0.16f + normalizedProgress * 1.15f;
            int n = _cameraSpiritRingLine.positionCount;
            for (int i = 0; i < n; i++)
            {
                float ang = (i / (float)n) * Mathf.PI * 2f;
                _cameraSpiritRingLine.SetPosition(i, new Vector3(center.x + Mathf.Cos(ang) * radius, y, center.z + Mathf.Sin(ang) * radius));
            }
            float alpha = Mathf.Clamp01(1f - normalizedProgress) * 0.92f;
            var c = Color.Lerp(new Color(0.42f, 0.95f, 1f, alpha), new Color(1f, 0.86f, 0.45f, alpha), normalizedProgress);
            _cameraSpiritRingLine.startColor = c;
            _cameraSpiritRingLine.endColor = c;
            _cameraSpiritRingLine.startWidth = Mathf.Lerp(0.16f, 0.03f, normalizedProgress);
            _cameraSpiritRingLine.endWidth = _cameraSpiritRingLine.startWidth;
        }

        private void TickCameraSpiritVfx(float unscaledDt)
        {
            if (_cameraSpiritOrbGo != null && _cameraSpiritOrbGo.activeSelf)
            {
                if (_cameraSpiritGlideT < 1f)
                {
                    PartyLeaderSwitchRules.EvaluateSpiritGlide(_cameraSpiritGlideT, out float eased, out float arcLift, out _);
                    Vector3 fromChest = _cameraSpiritFromPos + Vector3.up * 1.25f;
                    Vector3 toChest = (_heroActor != null ? _heroActor.position : CameraFocusPoint) + Vector3.up * 1.25f;
                    Vector3 orbPos = Vector3.Lerp(fromChest, toChest, eased);
                    orbPos.y += arcLift * 1.45f;
                    _cameraSpiritOrbGo.transform.position = orbPos;
                    float pulse = 0.30f + 0.12f * Mathf.Sin(_cameraSpiritGlideT * Mathf.PI);
                    _cameraSpiritOrbGo.transform.localScale = Vector3.one * pulse;

                    if (!_cameraSpiritArrivalTriggered && _cameraSpiritGlideT >= 0.82f)
                    {
                        _cameraSpiritArrivalTriggered = true;
                        TriggerPossessionArrivalRing(CameraFocusPoint);
                    }
                }
                else
                {
                    if (!_cameraSpiritArrivalTriggered)
                    {
                        _cameraSpiritArrivalTriggered = true;
                        TriggerPossessionArrivalRing(CameraFocusPoint);
                    }
                    if (_cameraSpiritOrbTrail != null) _cameraSpiritOrbTrail.emitting = false;
                    _cameraSpiritOrbGo.SetActive(false);
                }
            }

            if (_cameraSpiritRingTimer > 0f && _cameraSpiritRingGo != null && _cameraSpiritRingGo.activeSelf)
            {
                _cameraSpiritRingTimer = Mathf.Max(0f, _cameraSpiritRingTimer - unscaledDt);
                float p = 1f - (_cameraSpiritRingTimer / Mathf.Max(0.01f, PartyLeaderSwitchRules.PossessionArrivalRingDurationSeconds));
                UpdatePossessionArrivalRingGeometry(CameraFocusPoint, p);
                if (_cameraSpiritRingTimer <= 0f)
                    _cameraSpiritRingGo.SetActive(false);
            }
        }

        /// <summary>
        /// Órbita 360° livre (t532u): botão direito + arrastar no mundo, ou Ctrl + mexer o mouse. Sem trava de yaw;
        /// o pitch fica na faixa segura (CameraOrbitRules). Clique direito curto segue sendo a skill/UI. Menu/modal aberto (inclui os menus
        /// "moles" que não pausam o mundo, t536u: UIInputBlocker.AreConfirmKeysBlocked) cancela o gesto; ponteiro sobre UI não inicia.
        /// </summary>
        private float _camAutoFollowManualGrace;

        private void UpdateCameraOrbit(float dt)
        {
            if (float.IsNaN(_targetPitchDegrees))
                _targetPitchDegrees = _currentPitchDegrees = CameraOrbitRules.ClampPitch(CameraPitchDegrees);
            Vector2 orbit = CameraOrbitInput.Poll().OrbitDelta;
            bool manualOrbit = orbit.sqrMagnitude > 0f
                || GameInputBindings.IsHeld(GameInputAction.CameraLeft)
                || GameInputBindings.IsHeld(GameInputAction.CameraRight)
                || Mathf.Abs(DesktopInputRouter.GetRightStickVector().x) > 0.05f;
            if (orbit.sqrMagnitude > 0f)
            {
                _targetYawDegrees = CameraOrbitRules.ApplyYaw(_targetYawDegrees, orbit.x);
                _targetPitchDegrees = CameraOrbitRules.ApplyPitch(_targetPitchDegrees, orbit.y);
            }

            Vector3 heroFwd = _heroActor != null ? _heroActor.forward : Vector3.forward;
            heroFwd.y = 0f;
            Vector2 moveInput = DesktopInputRouter.GetMoveVector();
            bool heroMoving = moveInput.sqrMagnitude > 0.02f || IsClickMoving;
            bool inCombat = _worldCombat != null && (_worldCombat.HasLiveTarget || _worldCombat.IsInCombat);
            CameraAutoFollowRules.StepFluidFollow(
                GameSettingsManager.CameraMode,
                dt,
                manualOrbit,
                heroMoving,
                inCombat,
                heroFwd,
                heroMoving ? heroFwd : Vector3.zero,
                ref _camAutoFollowManualGrace,
                ref _targetYawDegrees,
                ref _targetPitchDegrees,
                CameraAutoFollowRules.IdealPitchDegrees);

            float orbitBlend = CameraOrbitRules.DampingFactor(dt);
            _currentYawDegrees = Mathf.LerpAngle(_currentYawDegrees, _targetYawDegrees, orbitBlend);
            _currentPitchDegrees = Mathf.Lerp(_currentPitchDegrees, _targetPitchDegrees, orbitBlend);
        }

        /// <summary>
        /// Migração única por entrada de cena (t666u): se a cena ainda serializa o antigo padrão isométrico (38° / 24 m),
        /// troca pelo preset atrás do herói. Valores customizados (qualquer outro par) são preservados.
        /// A câmera de campo não grava pitch/zoom em save nem em PlayerPrefs, então não há estado do jogador a sobrescrever.
        /// </summary>
        private void MigrateLegacyCameraPreset()
        {
            if (!CameraDefaultPreset.IsLegacyDefault(CameraPitchDegrees, CameraDistance)) return;
            CameraPitchDegrees = CameraDefaultPreset.PitchDegrees;
            CameraDistance = CameraDefaultPreset.Distance;
            _targetPitchDegrees = float.NaN;
            _currentPitchDegrees = float.NaN;
        }

        /// <summary>
        /// Volta a câmera ao ângulo padrão: pitch e zoom do preset e yaw atrás do herói (caminho mais curto, suavizado
        /// pela mesma órbita amortecida). Não mexe em colisão, mira, clique-para-mover nem alvo (só pitch/yaw/distância).
        /// </summary>
        public void ResetCameraToDefault(bool immediate = false)
        {
            float heroYaw = _heroActor != null ? _heroActor.eulerAngles.y : _targetYawDegrees;
            _targetYawDegrees = CameraDefaultPreset.YawBehindHero(_currentYawDegrees, heroYaw);
            _targetPitchDegrees = CameraOrbitRules.ClampPitch(CameraDefaultPreset.PitchDegrees);
            if (float.IsNaN(_currentPitchDegrees)) _currentPitchDegrees = _targetPitchDegrees;
            CameraDistance = Mathf.Clamp(CameraDefaultPreset.Distance, MinCameraDistance, MaxCameraDistance);
            if (immediate)
            {
                _currentYawDegrees = _targetYawDegrees;
                _currentPitchDegrees = _targetPitchDegrees;
                _smartYawOffsetDeg = 0f;
                _smartPitchLiftDeg = 0f;
                _collisionDistance = float.NaN;
                ApplyCameraTransform(immediate: true);
            }
        }

        private void ApplyCameraTransform(bool immediate)
        {
            if (TacticalCamera == null) return;
            float yaw = immediate ? _targetYawDegrees : _currentYawDegrees;
            float pitch = CameraPitchDegrees;
            if (!float.IsNaN(_currentPitchDegrees))
                pitch = immediate ? _targetPitchDegrees : _currentPitchDegrees;

            float dist = CameraDistance;
            if (immediate || !_cameraVisualFocusInitialized)
            {
                _cameraVisualFocusPoint = CameraFocusPoint;
                _cameraVisualFocusInitialized = true;
                _cameraSpiritGlideT = 1f;
            }
            else if (_cameraSpiritGlideT < 1f)
            {
                float step = Time.unscaledDeltaTime / Mathf.Max(0.05f, PartyLeaderSwitchRules.CameraSpiritGlideDurationSeconds);
                _cameraSpiritGlideT = Mathf.Min(1f, _cameraSpiritGlideT + step);
                PartyLeaderSwitchRules.EvaluateSpiritGlide(_cameraSpiritGlideT, out float eased, out float arcLift, out float zoomDip);
                _cameraVisualFocusPoint = Vector3.Lerp(_cameraSpiritFromPos, CameraFocusPoint, eased);
                _cameraVisualFocusPoint.y += arcLift;
                dist = Mathf.Max(MinCameraDistance * 0.82f, CameraDistance - zoomDip);
            }
            else
            {
                _cameraVisualFocusPoint = CameraFocusPoint;
            }

            float aimHeight = CameraCollisionRules.ComputeAimHeight(dist, MinCameraDistance);
            Vector3 aimOrigin = _cameraVisualFocusPoint + Vector3.up * aimHeight;
            float floorMinY = _cameraVisualFocusPoint.y + 0.42f;
            float desiredDist = dist;
            dist = ResolveCameraCollision(aimOrigin, yaw, pitch, desiredDist, floorMinY, immediate, out float effectiveYaw, out float effectivePitch);

            Vector3 fullCandPos = CameraCollisionRules.ComputeCandidateCameraPosition(aimOrigin, effectiveYaw, effectivePitch, desiredDist, floorMinY);
            Vector3 fullDelta = fullCandPos - aimOrigin;
            float fullLen = fullDelta.magnitude;
            Vector3 desiredCamPos = fullLen > 0.05f
                ? aimOrigin + (fullDelta / fullLen) * Mathf.Min(dist, fullLen)
                : fullCandPos;
            if (desiredCamPos.y < floorMinY) desiredCamPos.y = floorMinY;

            TacticalCamera.transform.position = desiredCamPos;
            TacticalCamera.transform.LookAt(aimOrigin);
            _smartOccluderFader.Update(TacticalCamera, _cameraVisualFocusPoint, aimOrigin, _cameraCollisionIgnore, immediate);
        }

        /// <summary>
        /// Câmera livre inteligente AAA: mantém 100% do ângulo escolhido pelo jogador quando livre. Ao encontrar
        /// obstáculo na linha real herói → câmera, eleva suavemente o pitch, desvia lateralmente em yaw ao redor de
        /// penhascos altos e só encurta abaixo do zoom mínimo como último recurso (sem alterar _targetYaw/_targetPitch).
        /// </summary>
        private float ResolveCameraCollision(
            Vector3 aimOrigin,
            float yaw,
            float pitch,
            float desired,
            float floorMinY,
            bool immediate,
            out float effectiveYaw,
            out float effectivePitch)
        {
            _cameraCollisionIgnore[0] = _heroActor;
            _cameraCollisionIgnore[1] = _partnerActor;
            _cameraCollisionIgnore[2] = _extraAllyActor;
            float emergencyFloor = Mathf.Min(desired, CameraCollisionRules.EmergencyMinDistance);
            CameraCollisionRules.ResolveSmartCameraPoseIntelligent(
                aimOrigin, yaw, pitch, desired, MinCameraDistance, emergencyFloor, _smartYawOffsetDeg,
                _cameraCollisionIgnore, out float smartYawOffset, out float smartPitch, out float smartDist,
                floorMinY: floorMinY);
            float targetLift = Mathf.Max(0f, smartPitch - pitch);
            float dt = Time.unscaledDeltaTime;
            if (immediate || float.IsNaN(_collisionDistance))
            {
                _smartYawOffsetDeg = smartYawOffset;
                _smartPitchLiftDeg = targetLift;
                effectiveYaw = yaw + _smartYawOffsetDeg;
                effectivePitch = Mathf.Clamp(pitch + _smartPitchLiftDeg, CameraOrbitRules.MinPitchDegrees, CameraCollisionRules.MaxSmartPitchDegrees);
                _collisionDistance = smartDist;
            }
            else
            {
                _smartYawOffsetDeg = CameraCollisionRules.SmoothSmartYawOffset(_smartYawOffsetDeg, smartYawOffset, dt);
                _smartPitchLiftDeg = CameraCollisionRules.SmoothSmartPitchOffset(_smartPitchLiftDeg, targetLift, dt);
                effectiveYaw = yaw + _smartYawOffsetDeg;
                effectivePitch = Mathf.Clamp(pitch + _smartPitchLiftDeg, CameraOrbitRules.MinPitchDegrees, CameraCollisionRules.MaxSmartPitchDegrees);
                Vector3 effCamPos = CameraCollisionRules.ComputeCandidateCameraPosition(aimOrigin, effectiveYaw, effectivePitch, desired, floorMinY);
                float liveBlocked = CameraCollisionRules.ResolveLineOfSightDistance(aimOrigin, effCamPos, emergencyFloor, _cameraCollisionIgnore);
                float targetDist = Mathf.Min(smartDist, liveBlocked);
                _collisionDistance = CameraCollisionRules.SmoothDistance(_collisionDistance, targetDist, dt);
            }
            return _collisionDistance;
        }

        // =========================================================================
        // API PÚBLICA (UI, TRANSIÇÕES, CHECKPOINTS 4 SLOTS, BAÚS, ANÃO & BOSS C)
        // =========================================================================
        public void OpenDwarfShopPanel()
        {
            EnsureHudAndModals();
            _dwarfShopPanel.OnShopTutorialCompleted -= HandleDwarfShopTutorialCompleted;
            _dwarfShopPanel.OnShopTutorialCompleted += HandleDwarfShopTutorialCompleted;
            _dwarfShopPanel.Open(Session, onClosed: () =>
            {
                if (SceneKind == KharDunSceneKind.CenarioC_CidadeDoKoorEColosso &&
                    _dwarfShopPanel != null &&
                    _dwarfShopPanel.TutorialCompletedDuringLastOpen &&
                    Session?.Chapter01Trilogy != null &&
                    Session.Chapter01Trilogy.KoorDwarfShopTutorialCompleted)
                {
                    SyncSceneVisualsWithProgress();
                }
            });
        }

        private void HandleDwarfShopTutorialCompleted(bool newlyCompleted)
        {
            if (Session?.Chapter01Trilogy == null) return;
            Session.Chapter01Trilogy.ActiveMap = Chapter01MapId.Map3_KharDunCenarioC;
            if (!Session.Chapter01Trilogy.KoorDwarfShopTutorialCompleted)
                newlyCompleted = Session.Chapter01Trilogy.CompleteKoorDwarfShopTutorial() || newlyCompleted;
            Session.SynchronizeChronologicalStoryProgress();
            SyncSceneVisualsWithProgress();
            Session.NotifyStateChanged();
            if (newlyCompleted)
            {
                ShowToast(PlanetDiscover.Core.LocalizationCatalog.T(
                    "✦ Tutorial do Shopping concluído! Nova missão: enfrente o Colosso Subterrâneo (BOSS) a Oeste!",
                    "✦ Shop Tutorial completed! New mission: face the Subterranean Colossus (BOSS) to the West!"));
            }
        }

        /// <summary>
        /// Ativa o Checkpoint 3D, levanta aliados caídos, grava o snapshot de rewind e executa um SAVE GAME COMPLETO
        /// no slot ativo da campanha (posição exata do herói + disco + nuvem VPS) ao passar perto.
        /// Clicar ou apertar [F] abre ainda os 4 Slots caso o jogador queira gerenciar ou carregar outro slot.
        /// </summary>
        private void ActivateAndAutoSaveCheckpoint(Transform cpSocket, bool openSaveSlotsModal)
        {
            if (Session == null) return;
            string sockName = cpSocket != null ? cpSocket.name : "Socket_Checkpoint_Auto";
            var prog = Session.Chapter01Trilogy;
            bool firstActivation = CheckpointFeedback.TryMarkFirst(Session, sockName);
            prog?.MarkCheckpointActivated(sockName);
            if (cpSocket != null)
                CheckpointMonolithVisual.FindOn(cpSocket)?.SetActivated(true, instant: false);

            _lastSafeSocketName = sockName;
            _worldCombat?.ReviveDownedPartyAtCheckpoint(isCampOrShip: false);

            // Persiste Save Game completo com pose real do herói de forma 100% isolada por campanha (nunca sobrescreve outra campanha!)
            string activeSceneName = UnityEngine.SceneManagement.SceneManager.GetActiveScene().name;
            if (string.IsNullOrWhiteSpace(activeSceneName)) activeSceneName = ResolveCurrentKharDunSceneName();
            string locationLabel = $"{ResolveCurrentKharDunLocationLabel()} — Checkpoint";
            Vector3 heroPos = _heroActor != null ? _heroActor.position : CameraFocusPoint;
            float heroYaw = _heroActor != null ? _heroActor.eulerAngles.y : Session.HeroYawDegrees;

            var saveRes = Session.ActivateAndPersistCheckpoint(
                sockName,
                locationLabel,
                activeSceneName,
                out int savedSlot,
                worldX: heroPos.x,
                worldZ: heroPos.z,
                yawDegrees: heroYaw);

            string bannerText = savedSlot >= 1
                ? PlanetDiscover.Core.LocalizationCatalog.T($"JOGO SALVO · Slot {savedSlot}", $"GAME SAVED · Slot {savedSlot}", Session.ActiveLanguage)
                : PlanetDiscover.Core.LocalizationCatalog.T("JOGO SALVO · Checkpoint", "GAME SAVED · Checkpoint", Session.ActiveLanguage);

            if (firstActivation || !openSaveSlotsModal)
                ShowCheckpointActivatedFeedback(bannerText);

            if (!openSaveSlotsModal && saveRes.Ok)
            {
                if (savedSlot >= 1)
                {
                    ShowToast(PlanetDiscover.Core.LocalizationCatalog.T(
                        $"✦ Jogo salvo automaticamente no Slot {savedSlot}! ([F] ou clique p/ 4 Slots)",
                        $"✦ Game auto-saved to Slot {savedSlot}! ([F] or click for 4 Slots)",
                        Session.ActiveLanguage));
                }
                else
                {
                    ShowToast(PlanetDiscover.Core.LocalizationCatalog.T(
                        "✦ Jogo salvo automaticamente na Campanha! (4 Slots ocupados — [F] p/ gerenciar)",
                        "✦ Campaign game auto-saved! (4 Slots full — [F] to manage)",
                        Session.ActiveLanguage));
                }
            }

            if (openSaveSlotsModal)
                OpenSaveSlotsPanel(locationLabel);
        }

        /// <summary>Feedback AAA de Save Game no Checkpoint: banner "JOGO SALVO · Slot X" + som (GameSfxKind.CheckpointSave).</summary>
        private void ShowCheckpointActivatedFeedback(string bannerText = null)
        {
            if (_checkpointBanner == null)
            {
                _checkpointBanner = FindFirstObjectByType<CheckpointBannerUI>();
                if (_checkpointBanner == null)
                {
                    var theme = FindFirstObjectByType<UIThemeAndPanelManager>();
                    if (theme == null) theme = gameObject.AddComponent<UIThemeAndPanelManager>();
                    theme.EnsureInitialized();
                    _checkpointBanner = gameObject.AddComponent<CheckpointBannerUI>();
                    _checkpointBanner.Initialize(theme);
                }
            }
            string label = !string.IsNullOrWhiteSpace(bannerText)
                ? bannerText
                : PlanetDiscover.Core.LocalizationCatalog.T("JOGO SALVO · Checkpoint", "GAME SAVED · Checkpoint", Session != null ? Session.ActiveLanguage : GameSettingsManager.CurrentLanguage);
            _checkpointBanner.ShowBanner(label);

            // Garante GameAudioManager global persistente + AudioListener ativo na cena.
            var audio = GameAudioManager.EnsureGlobal();
            audio?.EnsureInitialized(); // GameSfxKind.CheckpointSave toca pelo banner (ShowBanner → SfxBus → SfxEventRouter), não 2x
        }

        /// <summary>Painel de save: só salva/carrega (não cura mais — HP/MP só dormindo, com cura ou poção).</summary>
        public void OpenSaveSlotsPanel(string checkpointLabel)
        {
            EnsureHudAndModals();
            _saveSlotsPanel.Open(Session, checkpointLabel);
        }

        public void ActivateCenarioBHiddenPortalAfterCrystalPickup()
        {
            if (Session == null) Session = new GameSession();
            Session.Chapter01Trilogy.CenarioBCrystalBridgeMaterialized = true;
            Session.RecordCenarioBFloatingCrystalCollected();
            SyncCenarioBFloatingCrystalVisibility(collected: true);
            SyncCenarioBHiddenDoorAndAura(isOpen: true, snapIfAlreadyOpen: false);
            if (HiddenPortalStrongLight != null)
                HiddenPortalStrongLight.SetActive(false);
        }

        public bool TryEnterNextCenario()
        {
            if (MapTransitionLoadingController.IsAnyTransitioning) return true;
            SharedPhase1Session = Session;
            if (SceneKind == KharDunSceneKind.CenarioA_CrateraDaNave)
            {
                return MapTransitionLoadingController.TransitionToScene(SceneNameB, "chapter01_khardun_cavern", Session);
            }
            if (SceneKind == KharDunSceneKind.CenarioB_CavernaDos4Pilares)
            {
                if (!IsHiddenPortalActive) return false;
                return MapTransitionLoadingController.TransitionToScene(SceneNameC, "chapter01_khardun_cenarioC", Session);
            }
            if (SceneKind == KharDunSceneKind.CenarioC_CidadeDoKoorEColosso)
            {
                if (Session?.CenarioCBossDilemma == null ||
                    Session.CenarioCBossDilemma.Phase != CenarioCBossSequencePhase.DecisionResolved)
                    return false;

                CompleteCenarioCEscapeToReturnJourney();
                return true;
            }
            return false;
        }

        public bool CanBeamToMotherShipFromField() =>
            Session?.Journey != null && Session.Journey.IsBeamToMotherShipUnlocked;

        public void TeleportToMotherShipFromField()
        {
            Time.timeScale = 1f;
            if (Session == null) Session = SharedPhase1Session ?? new GameSession();
            if (!CanBeamToMotherShipFromField())
            {
                ShowToast(PlanetDiscover.Core.LocalizationCatalog.T(
                    "Conclua a 1ª fase (Khar-Dûn) e embarque na Nave-Mãe para liberar o teletransporte.",
                    "Complete Phase 1 (Khar-Dûn) and board the Mothership to unlock quantum teleport.",
                    GameSettingsManager.CurrentLanguage));
                return;
            }
            bool dwarfMission = Session.Journey != null && Session.Journey.IsDwarfForgeMissionActive;
            var targetDeck = dwarfMission
                ? PlanetDiscover.Core.World.MotherShipDeckLevel.Level2_EngineRoom
                : PlanetDiscover.Core.World.MotherShipDeckLevel.Level1_Cockpit;
            Session.EnterMotherShipDeck(targetDeck);
            Session.CurrentSaveLocationLabel = dwarfMission
                ? "Nave-Mãe — Deck 2 (Oficina do Anão)"
                : "Nave-Mãe — Deck 1 (Ponte de Comando)";
            ShowToast(PlanetDiscover.Core.LocalizationCatalog.T("Teletransportando para a Nave-Mãe...", "Beaming up to the Mothership...", GameSettingsManager.CurrentLanguage));
            LoadMotherShipScene();
        }

        private void LaunchCosmicAct1FromPhase1()
        {
            SharedPhase1Session = Session;
            if (Session != null)
            {
                Session.PendingCosmicStoryActId = PlanetDiscover.Core.Cosmos.CosmicStoryCampaignCatalog.Act1Id;
                Session.LaunchIntoSpaceFlight3D();
                Session.CurrentSaveLocationLabel = "Ato 1 do Cosmos — Rota da Nave-Mãe";
            }
            GameBootstrapController.PendingCrossScenePlanetResume = true;
            GameBootstrapController.PendingCrossSceneSpaceFlightLaunch = true;
            if (Application.isPlaying && Application.CanStreamedLevelBeLoaded("PlanetDiscover"))
            {
                MapTransitionLoadingController.TransitionToScene("PlanetDiscover", "cosmic_universe_map", Session);
            }
            else
            {
                LoadMotherShipScene();
            }
        }

        private void LoadMotherShipScene()
        {
            SharedPhase1Session = Session;
            if (Application.isPlaying && Application.CanStreamedLevelBeLoaded("Scene_MotherShip_Base"))
            {
                MapTransitionLoadingController.TransitionToScene("Scene_MotherShip_Base", "mothership_hub", Session);
            }
        }

        public ActionResult InteractWithCheckpoint(int manualSaveSlot1To4, string checkpointLabel)
        {
            if (Session == null) Session = new GameSession();
            if (Session.PlayerSquad != null)
            {
                for (int i = 0; i < Session.PlayerSquad.Count; i++)
                {
                    var u = Session.PlayerSquad[i];
                    if (u == null) continue;
                    if (u.IsDowned || u.CurrentHp <= 0) { u.IsDowned = false; u.DownedRoundsRemaining = 0; u.Statuses?.Clear(); u.CurrentHp = 1; }   // checkpoint não cura
                }
                ReviveCompanionBodiesIfAlive();
            }
            Session.CurrentSaveSceneName = UnityEngine.SceneManagement.SceneManager.GetActiveScene().name;
            return Session.SaveToManualSlot(manualSaveSlot1To4, checkpointLabel);
        }

        public bool TryOpenChestOnce(string chestSocketName)
        {
            if (Session == null) Session = new GameSession();
            return Session.Chapter01Trilogy.TryOpenChestOnce(chestSocketName);
        }

        public bool IsMiniBossDefeated(string miniBossSocketName) =>
            Session != null && Session.Chapter01Trilogy.IsMiniBossDefeated(miniBossSocketName);

        public void MarkMiniBossDefeatedPermanent(string miniBossSocketName)
        {
            if (Session == null) Session = new GameSession();
            Session.Chapter01Trilogy.MarkMiniBossDefeated(miniBossSocketName);
        }

        public ActionResult OnEnterCenarioCBossChamber()
        {
            if (Session == null) Session = new GameSession();
            bool shouldWarnBoss = !IsColossoAlreadyDefeated
                && BossBuffWarningModalOverlay.CanTriggerForBoss(Session, BossBuffWarningCatalog.ColossoSubterraneoId, IsColossoAlreadyDefeated);
            if (shouldWarnBoss)
                Session.MarkBossBuffWarningShown(BossBuffWarningCatalog.ColossoSubterraneoId);
            var res = Session.EnterCenarioCBossArenaWithAutoCheckpoint();
            // Merge com fix/boss-arena-no-checkpoint: a barreira corta o nav; o parceiro entra com o herói.
            NotifyCompanionsHeroRelocated(CompanionRelocateReason.Teleport);
            if (shouldWarnBoss)
            {
                BossBuffWarningModalOverlay.TryShowForBoss(
                    Session,
                    BossBuffWarningCatalog.ColossoSubterraneoId,
                    isFinalBoss: true,
                    onOpenInventory: () =>
                    {
                        if (this == null || gameObject == null) return;
                        var gui = GameplayUiRuntime.Ensure(gameObject, Session);
                        if (gui == null) return;
                        gui.RefreshCharacter(Session);
                        gui.CharacterModal?.Open(CharacterModalTab.Inventory);
                    },
                    isBossDefeated: IsColossoAlreadyDefeated,
                    isKoorCenarioC: true,
                    markShownBeforeInvoke: false);
            }
            return res;
        }

        private float _postBossCollapseDelayRemaining = -1f;

        public void OnCenarioCColossoDefeated()
        {
            if (Session == null) Session = new GameSession();
            _arenaLockdown?.OnBossDefeated();
            _arenaBarrier?.SetSolid(false);
            Session.CompleteCenarioCBossAndPlayTremorVideo();

            if (CutsceneVideoOverlay == null)
                CutsceneVideoOverlay = GetComponent<CutsceneVideoOverlayController>() ?? gameObject.AddComponent<CutsceneVideoOverlayController>();
            if (SlowMoDilemmaOverlay == null)
                SlowMoDilemmaOverlay = GetComponent<CenarioCSlowMoDilemmaOverlay>() ?? gameObject.AddComponent<CenarioCSlowMoDilemmaOverlay>();

            CutsceneVideoOverlay.TryPlayCutscene(
                KharDunCenarioCBossDilemmaState.TremorVideoCueId,
                onFinished: () =>
                {
                    // 5 segundos após derrotar o Boss, a caverna começa a desmoronar e abre a escolha automaticamente!
                    _postBossCollapseDelayRemaining = KharDunCenarioCBossDilemmaState.PostBossCollapseDelaySeconds;
                    SyncSceneVisualsWithProgress();
                    ShowToast("O Colosso Subterrâneo foi derrotado! A caverna começa a tremer...");
                },
                playVideoAudio: true);
        }

        private CavernCollapseFallingRocksController EnsureCavernCollapseRocksController()
        {
            if (CavernCollapseRocks == null)
                CavernCollapseRocks = GetComponent<CavernCollapseFallingRocksController>() ?? gameObject.AddComponent<CavernCollapseFallingRocksController>();
            return CavernCollapseRocks;
        }

        private void OpenCenarioCDoorDilemma()
        {
            if (Session == null) return;
            if (SlowMoDilemmaOverlay == null)
                SlowMoDilemmaOverlay = GetComponent<CenarioCSlowMoDilemmaOverlay>() ?? gameObject.AddComponent<CenarioCSlowMoDilemmaOverlay>();
            if (SlowMoDilemmaOverlay.IsActive) return;

            Session.BeginCenarioCSlowMoDecision();
            SlowMoDilemmaOverlay.BeginSlowMoDecision(
                Session,
                onResolved: OnCenarioCDilemmaResolved,
                onTimedOutDeath: HandleCenarioCCollapseTimedOutDeath);
        }

        private void OnCenarioCDilemmaResolved(CenarioCDilemmaChoice choice)
        {
            if (choice == CenarioCDilemmaChoice.AbandonCityGoDirect)
            {
                BeginCenarioCAbandonEscapeToCaveExit();
                return;
            }

            if (choice == CenarioCDilemmaChoice.SaveCidadeDoKoor)
            {
                EnsureCavernCollapseRocksController()?.SetCollapseActive(true, HeroTransform, _ => _currentHeroGroundY);
                SyncSceneVisualsWithProgress();
                var d = Session?.CenarioCBossDilemma;
                if (d != null && d.EvacuationCountdownActive)
                    SlowMoDilemmaOverlay?.UpdateEvacuationCountdownHud(true, d.RemainingEvacuationSeconds, awaitingDwarfTalk: d.AwaitingDwarfEvacuationTalk);
                ShowToast("A saída à frente desabou! Você tem 2 minutos — corra de volta à Vila de Koor e fale com O Anão!");
            }
        }

        private void TickCenarioCCavernCollapseSequence(float dt)
        {
            if (SceneKind != KharDunSceneKind.CenarioC_CidadeDoKoorEColosso || Session?.CenarioCBossDilemma == null)
                return;

            var dilemma = Session.CenarioCBossDilemma;

            // Etapa 1: 5 segundos após matar o Boss, a caverna começa a desmoronar e abre a escolha automaticamente (sem botão/porta no corredor!)
            if (_postBossCollapseDelayRemaining > 0f)
            {
                if (InvulnerabilityGuard.IsInvulnerable)
                    return;
                _postBossCollapseDelayRemaining -= dt;
                if (_postBossCollapseDelayRemaining <= 0f)
                {
                    _postBossCollapseDelayRemaining = -1f;
                    Session.BeginCenarioCCavernCollapseToDoor();
                    EnsureCavernCollapseRocksController()?.SetCollapseActive(true, HeroTransform, _ => _currentHeroGroundY);
                    CombatCameraFeel.TriggerShake(0.45f, 0.70f);
                    SyncSceneVisualsWithProgress();
                    OpenCenarioCDoorDilemma();
                }
                return;
            }

            if (dilemma.IsCavernCollapsing)
            {
                var rocks = EnsureCavernCollapseRocksController();
                if (rocks != null && !rocks.IsCollapsing)
                    rocks.SetCollapseActive(true, HeroTransform, _ => _currentHeroGroundY);
            }
            else if (CavernCollapseRocks != null && CavernCollapseRocks.IsCollapsing)
            {
                CavernCollapseRocks.SetCollapseActive(false);
            }

            // Fallback seguro para saves antigos carregados já em CavernCollapsingToDoor, PlayingTremorVideo sem vídeo ativo,
            // ou SlowMoDecisionActive sem overlay ativo: abre a escolha direto sem travar.
            bool videoPlaying = CutsceneVideoOverlay != null && CutsceneVideoOverlay.IsPlaying;
            bool overlayActive = SlowMoDilemmaOverlay != null && SlowMoDilemmaOverlay.IsActive;
            bool stuckInTremorVideo = dilemma.Phase == CenarioCBossSequencePhase.PlayingTremorVideo
                && !videoPlaying
                && _postBossCollapseDelayRemaining <= 0f;
            bool stuckInSlowMo = dilemma.Phase == CenarioCBossSequencePhase.SlowMoDecisionActive && !overlayActive;
            if ((dilemma.Phase == CenarioCBossSequencePhase.CavernCollapsingToDoor && !overlayActive)
                || stuckInTremorVideo
                || stuckInSlowMo)
            {
                OpenCenarioCDoorDilemma();
                return;
            }

            // Etapa 2: após escolher salvar a Vila de Koor, contagem regressiva de 2 minutos (120s) correndo até falar com O Anão e sair pelo portal de entrada!
            if (dilemma.EvacuationCountdownActive && !dilemma.BacktrackEscapeCompleted)
            {
                if (SlowMoDilemmaOverlay == null)
                    SlowMoDilemmaOverlay = GetComponent<CenarioCSlowMoDilemmaOverlay>() ?? gameObject.AddComponent<CenarioCSlowMoDilemmaOverlay>();

                // Chegou na entrada da caverna antes do tempo zerar (após avisar O Anão) -> escapa imediatamente!
                if (HeroTransform != null && !dilemma.AwaitingDwarfEvacuationTalk)
                {
                    Transform entrySock = FindSocket("Socket_EntryPortal_FromCenarioB");
                    if (entrySock != null)
                    {
                        float distEntry = Vector2.Distance(
                            new Vector2(HeroTransform.position.x, HeroTransform.position.z),
                            new Vector2(entrySock.position.x, entrySock.position.z));
                        if (distEntry <= 4.6f)
                        {
                            CompleteCenarioCEscapeToReturnJourney();
                            return;
                        }
                    }
                }

                bool timedOut = !InvulnerabilityGuard.IsInvulnerable && Session.TickCenarioCEvacuationEscape(dt);
                SlowMoDilemmaOverlay?.UpdateEvacuationCountdownHud(!timedOut, dilemma.RemainingEvacuationSeconds, awaitingDwarfTalk: dilemma.AwaitingDwarfEvacuationTalk);
                if (timedOut)
                    HandleCenarioCCollapseTimedOutDeath();
            }
            else if (SlowMoDilemmaOverlay != null && SlowMoDilemmaOverlay.IsEvacuationHudVisible)
            {
                SlowMoDilemmaOverlay.UpdateEvacuationCountdownHud(false, 0f);
            }
        }

        /// <summary>
        /// Opção 2 (abandonar todos): para pedras/timers, toca o vídeo da vila caindo (se existir)
        /// e uma transição curta de desabamento, depois coloca o grupo na saída da caverna (Cenário A).
        /// Se o vídeo faltar, a transição ainda corre — não há softlock.
        /// </summary>
        private void BeginCenarioCAbandonEscapeToCaveExit()
        {
            CavernCollapseRocks?.SetCollapseActive(false);
            SlowMoDilemmaOverlay?.UpdateEvacuationCountdownHud(false, 0f);
            Session?.ConfirmCenarioCAbandonEscapeToCaveExit();
            CombatCameraFeel.TriggerShake(
                CenarioCAbandonEscapeTransition.ShakeAmplitude,
                CenarioCAbandonEscapeTransition.ShakeDurationSeconds);

            Action finish = FinishCenarioCAbandonEscapeToCaveExit;
            if (CutsceneVideoOverlay == null)
                CutsceneVideoOverlay = GetComponent<CutsceneVideoOverlayController>() ?? gameObject.AddComponent<CutsceneVideoOverlayController>();

            bool playing = CutsceneVideoOverlay.TryPlayCutscene(
                KharDunCenarioCBossDilemmaState.KoorFallsVideoCueId,
                onFinished: () =>
                {
                    if (Session?.CenarioCBossDilemma != null)
                        Session.CenarioCBossDilemma.KoorFallsVideoPlayed = true;
                    PlayCenarioCAbandonCollapseTransition(finish);
                });
            if (!playing)
                PlayCenarioCAbandonCollapseTransition(finish);
        }

        private void PlayCenarioCAbandonCollapseTransition(Action onFinished)
        {
            var fx = GetComponent<CenarioCAbandonEscapeTransition>() ?? gameObject.AddComponent<CenarioCAbandonEscapeTransition>();
            fx.Play(onFinished);
        }

        /// <summary>
        /// Fecha a fuga por abandono: checkpoint e spawn na saída da caverna (arco do Cenário A).
        /// Não transita pelo Cenário B. Em Edit Mode só atualiza o estado / socket pendente.
        /// </summary>
        private void FinishCenarioCAbandonEscapeToCaveExit()
        {
            if (MapTransitionLoadingController.IsAnyTransitioning) return;

            CavernCollapseRocks?.SetCollapseActive(false);
            SlowMoDilemmaOverlay?.UpdateEvacuationCountdownHud(false, 0f);
            Session?.ConfirmCenarioCAbandonEscapeToCaveExit();
            if (Session?.MainStory != null)
                MainStoryChroniclesCatalog.RecordAnchorFateAndLesson(Session.MainStory, 1, ChapterConsequenceStance.ShortcutAtCost);

            SharedPhase1Session = Session;
            PendingReturnSpawnSocketId = CenarioCAbandonEscapeRules.CaveExitSocketId;
            _lastSafeSocketName = CenarioCAbandonEscapeRules.CaveExitSocketId;
            if (Application.isPlaying)
                SyncSceneVisualsWithProgress();

            ShowToast(PlanetDiscover.Core.LocalizationCatalog.T(
                "Você saiu da caverna! A Vila de Koor ficou para trás. Siga até a Nave Acidentada na Cratera.",
                "You made it out of the cave! Koor Village was left behind. Head to the Crashed Ship in the Crater."));

            if (Application.isPlaying && Application.CanStreamedLevelBeLoaded(SceneNameA))
            {
                MapTransitionLoadingController.TransitionToScene(
                    SceneNameA,
                    CenarioCAbandonEscapeRules.CaveExitMapTransitionId,
                    Session);
            }
        }

        /// <summary>
        /// Escapou do desabamento do Cenário C dentro do tempo (25s)!
        /// Encerra o cronômetro e as pedras imediatamente e inicia o retorno pelos mapas:
        /// Cenário C → Cenário B → Cenário A → Nave Acidentada (onde acontece o diálogo com O Anão + vídeo de conserto → Nave-Mãe).
        /// </summary>
        private void CompleteCenarioCEscapeToReturnJourney()
        {
            if (MapTransitionLoadingController.IsAnyTransitioning) return;

            CavernCollapseRocks?.SetCollapseActive(false);
            SlowMoDilemmaOverlay?.UpdateEvacuationCountdownHud(false, 0f);

            var dilemma = Session?.CenarioCBossDilemma;
            dilemma?.BeginReturnJourneyToCrashedShip();
            Session?.Chapter01Trilogy?.UpdateObjectiveAfterCenarioCDilemma(dilemma);
            if (Session?.Chapter01Trilogy != null)
                Session.Chapter01Trilogy.CenarioBCrystalBridgeMaterialized = true;

            SharedPhase1Session = Session;
            PendingReturnSpawnSocketId = "Socket_HiddenPortal_West";
            SyncSceneVisualsWithProgress();

            bool dwarfRescued = dilemma == null || !dilemma.KorrCityAbandoned;
            ShowToast(dwarfRescued
                ? PlanetDiscover.Core.LocalizationCatalog.T(
                    "Vocês escaparam do desabamento! Volte pelos mapas até a Nave Acidentada na Cratera para falar com O Anão!",
                    "You escaped the collapse! Travel back through the maps to the Crashed Ship in the Crater to meet the Dwarf!")
                : PlanetDiscover.Core.LocalizationCatalog.T(
                    "Você escapou do desabamento! Volte pelos mapas até a Nave Acidentada na Cratera!",
                    "You escaped the collapse! Travel back through the maps to the Crashed Ship in the Crater!"));

            if (Application.isPlaying && Application.CanStreamedLevelBeLoaded(SceneNameB))
            {
                MapTransitionLoadingController.TransitionToScene(SceneNameB, "chapter01_khardun_cavern", Session);
            }
        }

        private void TickReturnJourneyProximity()
        {
            if (!IsPendingReturnToCrashedShip || HeroTransform == null || MapTransitionLoadingController.IsAnyTransitioning)
                return;

            if (SceneKind == KharDunSceneKind.CenarioB_CavernaDos4Pilares)
            {
                Transform stairsSock = FindSocket("Socket_EntryStairs_CenarioB");
                if (stairsSock != null)
                {
                    float distStairs = Vector2.Distance(
                        new Vector2(HeroTransform.position.x, HeroTransform.position.z),
                        new Vector2(stairsSock.position.x, stairsSock.position.z));
                    if (distStairs <= 4.2f)
                    {
                        ReturnFromCenarioBToCenarioA();
                    }
                }
            }
        }

        private void ReturnFromCenarioBToCenarioA()
        {
            if (MapTransitionLoadingController.IsAnyTransitioning) return;
            SharedPhase1Session = Session;
            if (Session?.Chapter01Trilogy != null)
                Session.Chapter01Trilogy.ActiveMap = Chapter01MapId.Map1_KharDunSurface;
            PendingReturnSpawnSocketId = "Socket_CaveEntrance_Arch";
            if (Application.isPlaying && Application.CanStreamedLevelBeLoaded(SceneNameA))
            {
                MapTransitionLoadingController.TransitionToScene(SceneNameA, "chapter01_khardun_crater", Session);
            }
        }

        private void ReturnFromCenarioCToCenarioB()
        {
            if (MapTransitionLoadingController.IsAnyTransitioning) return;
            SharedPhase1Session = Session;
            if (Session?.Chapter01Trilogy != null)
                Session.Chapter01Trilogy.ActiveMap = Chapter01MapId.Map2_KharDunCavern;
            PendingReturnSpawnSocketId = "Socket_HiddenPortal_West";
            if (Application.isPlaying && Application.CanStreamedLevelBeLoaded(SceneNameB))
            {
                MapTransitionLoadingController.TransitionToScene(SceneNameB, "chapter01_khardun_cavern", Session);
            }
        }

        /// <summary>
        /// No retorno ao Cenário A (Cratera da Nave) com O Anão salvo, instancia O Anão 3D vivo ao lado da Nave Acidentada
        /// aguardando o herói para o diálogo de agradecimento ("Nada disso! Agora você é da família!") + vídeo de conserto.
        /// </summary>
        private void EnsureCenarioAReturnDwarfByCrashedShip()
        {
            if (SceneKind != KharDunSceneKind.CenarioA_CrateraDaNave) return;
            if (!IsPendingReturnToCrashedShip) return;
            if (Session?.CenarioCBossDilemma != null && Session.CenarioCBossDilemma.KorrCityAbandoned) return;
            if (_cenarioAReturnDwarfActor != null) return;

            Transform shipSock = FindSocket("Socket_CrashedShip");
            if (shipSock == null) return;

            var prefab = Resources.Load<GameObject>("Models/KharDun/npc_koor_dwarf_merchant");
            if (prefab == null) return;

            Vector3 candidate = _gridA != null
                ? new Vector3(KharDunCenarioAGridData.GridToWorldX(10), _gridA.GetWorldYAt(10, 18), KharDunCenarioAGridData.GridToWorldZ(18))
                : shipSock.position + new Vector3(4.5f, 0f, -2.5f);
            HeroRuntimeSpawnAndLocomotion.SnapToNearestWalkable(candidate, IsWorldPointStandable, out Vector3 validPos, out float gridY);
            float groundY = HeroRuntimeSpawnAndLocomotion.SampleGroundY(validPos, gridY, _heroActor, _partnerActor);

            var dwarfGo = Instantiate(prefab);
            dwarfGo.name = "Dwarf_ReturnByCrashedShip";
            dwarfGo.transform.position = new Vector3(validPos.x, groundY, validPos.z);
            dwarfGo.transform.rotation = Quaternion.Euler(0f, 65f, 0f);

            // Normaliza altura para 1,48 m (mesma escala canônica da Vila de Koor) e encosta os pés no piso 3D
            var rends = dwarfGo.GetComponentsInChildren<Renderer>(true);
            if (rends != null && rends.Length > 0)
            {
                Bounds b = rends[0].bounds;
                for (int i = 1; i < rends.Length; i++)
                    if (rends[i] != null) b.Encapsulate(rends[i].bounds);
                if (b.size.y > 0.05f)
                {
                    float scaleFactor = 1.48f / b.size.y;
                    dwarfGo.transform.localScale *= scaleFactor;
                    Bounds b2 = rends[0].bounds;
                    for (int i = 1; i < rends.Length; i++)
                        if (rends[i] != null) b2.Encapsulate(rends[i].bounds);
                    dwarfGo.transform.position += Vector3.up * (groundY - b2.min.y);
                }
            }

            KharDunMonsterVisuals.ApplyKharDunMonsterTexturesIfUntextured(dwarfGo, "Models/KharDun/npc_koor_dwarf_merchant");
            var staleLod = dwarfGo.GetComponent<LODGroup>();
            if (staleLod != null) Destroy(staleLod);
            foreach (var smr in dwarfGo.GetComponentsInChildren<SkinnedMeshRenderer>(true))
                if (smr != null) smr.updateWhenOffscreen = true;

            var cap = dwarfGo.GetComponent<CapsuleCollider>() ?? dwarfGo.AddComponent<CapsuleCollider>();
            cap.isTrigger = true;
            float invScale = 1f / Mathf.Max(0.01f, Mathf.Abs(dwarfGo.transform.lossyScale.y));
            cap.center = new Vector3(0f, 0.85f * invScale, 0f);
            cap.radius = 0.75f * invScale;
            cap.height = 1.85f * invScale;

            HeroRuntimeSpawnAndLocomotion.AttachAmbientHumanoidAnimation(
                dwarfGo, HeroMotionState.IdleOrStop, 0.35f, false, "npc_koor_dwarf_merchant");
            var livingDwarf = dwarfGo.GetComponent<DwarfBlacksmithLivingController>() ?? dwarfGo.AddComponent<DwarfBlacksmithLivingController>();
            livingDwarf.Configure(heroTarget: _heroActor, isInMotherShip: false);

            _cenarioAReturnDwarfActor = dwarfGo.transform;
        }

        private string ResolveHeroDisplayName()
        {
            if (Session?.PlayerSquad != null && Session.PlayerSquad.Count > 0 &&
                !string.IsNullOrWhiteSpace(Session.PlayerSquad[0].Name))
                return Session.PlayerSquad[0].Name.Trim();
            if (Session?.Journey != null && !string.IsNullOrWhiteSpace(Session.Journey.HeroName))
                return Session.Journey.HeroName.Trim();
            return GameSettingsManager.HeroGender == HeroProtagonistGender.Female ? "Aelira" : "Kael";
        }

        public static List<Chapter01DialogueLine> BuildCrashedShipDwarfFamilyDialogueLines(string heroName)
        {
            string hero = string.IsNullOrWhiteSpace(heroName) ? "Kael" : heroName.Trim();
            string dwarfSpeaker = PlanetDiscover.Core.LocalizationCatalog.T("O Anão", "The Dwarf");
            return new List<Chapter01DialogueLine>
            {
                new Chapter01DialogueLine
                {
                    Speaker = hero,
                    PortraitKey = "hero",
                    Text = PlanetDiscover.Core.LocalizationCatalog.T(
                        "Mestre Anão... muito obrigado por tudo! Sem a sua ajuda lá embaixo e aqui na cratera, jamais conseguiríamos colocar nossa nave de pé de novo.",
                        "Master Dwarf... thank you so much for everything! Without your help down there and here in the crater, we could never get our ship flying again.")
                },
                new Chapter01DialogueLine
                {
                    Speaker = dwarfSpeaker,
                    PortraitKey = "npc_koor_dwarf",
                    Text = PlanetDiscover.Core.LocalizationCatalog.T(
                        "Nada disso! Agora você é da família!",
                        "Not at all! Now you're family!")
                },
                new Chapter01DialogueLine
                {
                    Speaker = dwarfSpeaker,
                    PortraitKey = "npc_koor_dwarf",
                    Text = PlanetDiscover.Core.LocalizationCatalog.T(
                        "Você enfrentou o Colosso e arriscou a própria vida para salvar toda a Vila de Koor. Afasta um pouquinho — deixa comigo que eu vou consertar essa Nave-Mãe agora mesmo!",
                        "You faced the Colossus and risked your own life to save all of Koor Village. Step back a bit — leave it to me, I'll repair this Mothership right now!")
                }
            };
        }

        private Vector3? ResolveCrashedShipDialogueHeadAnchor(EncounterSpeakerRole role)
        {
            Transform actor = role == EncounterSpeakerRole.Mentor
                ? (_cenarioAReturnDwarfActor != null ? _cenarioAReturnDwarfActor : FindSocket("Socket_CrashedShip"))
                : _heroActor;
            if (actor == null) return null;
            var anim = actor.GetComponentInChildren<Animator>();
            var head = anim != null && anim.isHuman ? anim.GetBoneTransform(HumanBodyBones.Head) : null;
            if (head != null) return head.position + Vector3.up * (role == EncounterSpeakerRole.Mentor ? 0.42f : 0.38f);
            return actor.position + Vector3.up * (role == EncounterSpeakerRole.Mentor ? 1.75f : 2.1f);
        }

        private void StartDwarfEvacuationGratitudeDialogue()
        {
            if (_dwarfEvacuationDialogueRunning) return;
            var dilemma = Session?.CenarioCBossDilemma;
            if (dilemma == null || !dilemma.AwaitingDwarfEvacuationTalk) return;

            _dwarfEvacuationDialogueRunning = true;
            ClearClickMove();
            _nearestInteractable = null;
            _nearestInteractableName = "";
            HD2DCameraRig.CancelGlobalShake();
            _worldCombat?.ExitEngagedCombat();
            EnsureCavernCollapseRocksController()?.SetPaused(true);
            SlowMoDilemmaOverlay?.UpdateEvacuationCountdownHud(
                true, dilemma.RemainingEvacuationSeconds, awaitingDwarfTalk: true, paused: true);

            var lang = GameSettingsManager.CurrentLanguage;
            var lines = KoorDwarfEvacuationDialogueCatalog.BuildDialogueLines(lang, ResolveHeroDisplayName());
            if (_balloonDialogue == null) _balloonDialogue = SpeechBalloonDialogueOverlay.Ensure(transform);
            if (_balloonDialogue == null)
            {
                FinishDwarfEvacuationGratitudeDialogue(lang);
                return;
            }
            Camera cam = TacticalCamera != null ? TacticalCamera : Camera.main;
            _balloonDialogue.Begin(
                lines,
                ResolveDwarfEvacuationHeadAnchor,
                cam,
                onFinished: _ => FinishDwarfEvacuationGratitudeDialogue(lang),
                captureCamera: false,
                preLocalized: true);
        }

        private void FinishDwarfEvacuationGratitudeDialogue(GameLanguage lang)
        {
            if (!_dwarfEvacuationDialogueRunning) return;
            _dwarfEvacuationDialogueRunning = false;
            EnsureCavernCollapseRocksController()?.SetPaused(false);

            var dilemma = Session?.CenarioCBossDilemma;
            if (dilemma != null && dilemma.AwaitingDwarfEvacuationTalk)
                Session.TalkToDwarfForCenarioCEvacuation();

            dilemma = Session?.CenarioCBossDilemma;
            bool countdownActive = dilemma != null && dilemma.EvacuationCountdownActive && !dilemma.BacktrackEscapeCompleted;
            SlowMoDilemmaOverlay?.UpdateEvacuationCountdownHud(
                countdownActive,
                dilemma != null ? dilemma.RemainingEvacuationSeconds : 0f,
                awaitingDwarfTalk: dilemma != null && dilemma.AwaitingDwarfEvacuationTalk,
                paused: false);
            SyncSceneVisualsWithProgress();
            ShowToast(KoorDwarfEvacuationDialogueCatalog.GetAfterTalkToast(lang));
        }

        private Vector3? ResolveDwarfEvacuationHeadAnchor(EncounterSpeakerRole role)
        {
            Transform actor = role == EncounterSpeakerRole.Mentor
                ? (_cenarioCDwarfActor != null ? _cenarioCDwarfActor : FindSocket("Socket_NPC_DwarfMerchant"))
                : _heroActor;
            if (actor == null) return null;
            var anim = actor.GetComponentInChildren<Animator>();
            var head = anim != null && anim.isHuman ? anim.GetBoneTransform(HumanBodyBones.Head) : null;
            if (head != null) return head.position + Vector3.up * (role == EncounterSpeakerRole.Mentor ? 0.42f : 0.38f);
            return actor.position + Vector3.up * (role == EncounterSpeakerRole.Mentor ? 1.75f : 2.1f);
        }

        private void TriggerCrashedShipReturnSequence()
        {
            if (_crashedShipReturnSequenceActive || MapTransitionLoadingController.IsAnyTransitioning) return;
            _crashedShipReturnSequenceActive = true;
            ClearClickMove();
            _nearestInteractable = null;
            _nearestInteractableName = "";

            bool dwarfRescued = Session?.CenarioCBossDilemma == null || !Session.CenarioCBossDilemma.KorrCityAbandoned;
            if (!dwarfRescued)
            {
                FinishCrashedShipRepairAndBoardMotherShip();
                return;
            }

            EnsureCenarioAReturnDwarfByCrashedShip();
            if (_heroActor != null && _cenarioAReturnDwarfActor != null)
            {
                Vector3 toDwarf = _cenarioAReturnDwarfActor.position - _heroActor.position;
                toDwarf.y = 0f;
                if (toDwarf.sqrMagnitude > 0.01f)
                {
                    _heroActor.rotation = Quaternion.LookRotation(toDwarf.normalized, Vector3.up);
                    _cenarioAReturnDwarfActor.rotation = Quaternion.LookRotation(-toDwarf.normalized, Vector3.up);
                }
            }

            if (_balloonDialogue == null) _balloonDialogue = SpeechBalloonDialogueOverlay.Ensure(transform);
            var lines = BuildCrashedShipDwarfFamilyDialogueLines(ResolveHeroDisplayName());
            Camera cam = TacticalCamera != null ? TacticalCamera : Camera.main;
            _balloonDialogue.Begin(
                lines,
                ResolveCrashedShipDialogueHeadAnchor,
                cam,
                onFinished: _ => PlayDwarfShipRepairVideoThenBoardMotherShip(),
                captureCamera: false);
        }

        private void PlayDwarfShipRepairVideoThenBoardMotherShip()
        {
            if (CutsceneVideoOverlay == null)
                CutsceneVideoOverlay = GetComponent<CutsceneVideoOverlayController>() ?? gameObject.AddComponent<CutsceneVideoOverlayController>();

            CutsceneVideoOverlay.TryPlayStoryCutscene(
                CutsceneVideoOverlayController.Chapter01DwarfShipRepairVideoRelativePath,
                onCompleted: _ => FinishCrashedShipRepairAndBoardMotherShip(),
                hideHud: true,
                playVideoAudio: true);
        }

        private void FinishCrashedShipRepairAndBoardMotherShip()
        {
            Session?.CenarioCBossDilemma?.CompleteReturnToCrashedShipAndRepair();
            CompleteCenarioCEscapeAndBoardMotherShip();
        }

        private void CompleteCenarioCEscapeAndBoardMotherShip()
        {
            CavernCollapseRocks?.SetCollapseActive(false);
            SlowMoDilemmaOverlay?.UpdateEvacuationCountdownHud(false, 0f);
            if (Session?.CenarioCBossDilemma != null && Session.CenarioCBossDilemma.MustBacktrackThroughEntry)
                Session.Chapter01Trilogy?.CompleteBacktrackAndFinishPhase1(Session.CenarioCBossDilemma);
            if (Session?.MainStory != null)
            {
                bool rescued = Session.CenarioCBossDilemma == null || !Session.CenarioCBossDilemma.KorrCityAbandoned;
                MainStoryChroniclesCatalog.RecordAnchorFateAndLesson(
                    Session.MainStory,
                    1,
                    rescued ? ChapterConsequenceStance.CompassionBrutalHorde : ChapterConsequenceStance.ShortcutAtCost);
            }
            var shipRes = Session != null ? Session.CompleteCenarioCBacktrackEscapeToShip() : ActionResult.Success("FASE 1 CONCLUÍDA! Decolando no Caça ANU-00 para o Ato 1 do Cosmos!");
            SharedPhase1Session = Session;
            SyncSceneVisualsWithProgress();
            ShowToast(shipRes.Ok ? shipRes.Message : "FASE 1 CONCLUÍDA! Decolando no Caça ANU-00 para o Ato 1 do Cosmos!");
            LaunchCosmicAct1FromPhase1();
        }

        private void HandleCenarioCCollapseTimedOutDeath()
        {
            _postBossCollapseDelayRemaining = -1f;
            CavernCollapseRocks?.SetCollapseActive(false);
            SlowMoDilemmaOverlay?.UpdateEvacuationCountdownHud(false, 0f);
            _bossEntryTriggered = false;
            _lastSafeSocketName = "Socket_Checkpoint_BossEntry";

            if (Session?.PlayerSquad != null)
            {
                foreach (var u in Session.PlayerSquad)
                {
                    if (u == null) continue;
                    u.IsDowned = false;
                    u.DownedRoundsRemaining = 0;
                    u.Statuses?.Clear();
                    u.CurrentHp = u.MaxHp;
                    u.CurrentMp = u.MaxMp;
                }
            }

            if (Application.isPlaying)
            {
                TimeLoopRewindOverlay.Play(
                    "A caverna desabou antes da fuga! Voltando no tempo para a entrada do Boss — derrote o Colosso novamente!",
                    midRestore: () =>
                    {
                        ApplyDeathRewindToWorld();
                        _worldCombat?.ResetBossAndEnemiesForCollapseRewind();
                    });
            }
            else
            {
                ApplyDeathRewindToWorld();
                _worldCombat?.ResetBossAndEnemiesForCollapseRewind();
            }

            ShowToast("VOCÊ MORREU NO DESABAMENTO! Voltando ao Checkpoint do Boss — derrote o Colosso Subterrâneo novamente!");
        }

        private bool _kharDunSurvivalRewindPending;

        private void TickKharDunCosmicTimeAndSurvival(float dt, bool paused)
        {
            if (Session == null || _kharDunSurvivalRewindPending) return;
            if (TimeLoopRewindOverlay.IsPlaying) return;
            if (InvulnerabilityGuard.IsInvulnerable) return;
            var surv = Session.TickCosmicTimeAndSurvival(dt, paused);
            if (surv == null) return;

            if (surv.SecondaryDeathMessages.Count > 0)
                ShowToast(surv.SecondaryDeathMessages[0]);
            else if (surv.WarningMessages.Count > 0)
                ShowToast(surv.WarningMessages[0]);

            if (surv.TriggerGameOver)
                TriggerKharDunSurvivalGameOver(surv.GameOverReason);
        }

        private void TriggerKharDunSurvivalGameOver(string reason)
        {
            if (Session == null || _kharDunSurvivalRewindPending) return;
            _kharDunSurvivalRewindPending = true;
            string lore = string.IsNullOrWhiteSpace(reason)
                ? "GAME OVER — Fome e Sede esgotadas! Retornando ao último Checkpoint..."
                : reason;

            void Restore()
            {
                Session.TryRewindToLastCheckpoint(out _);
                ApplyDeathRewindToWorld();
                _kharDunSurvivalRewindPending = false;
            }

            if (Application.isPlaying)
                TimeLoopRewindOverlay.Play(lore, midRestore: Restore);
            else
                Restore();

            ShowToast(lore);
        }

        /// <summary>
        /// Tutorial introdutório: usa a ficha/configurações do GameplayUiRuntime (atalhos rebindáveis do
        /// GameplayShortcutRouter) — sem uma segunda ficha nem um segundo leitor de I/C/Esc.
        /// </summary>
        private void EnsureGameplayTutorial()
        {
            var gui = GameplayUiRuntime.Ensure(gameObject, Session);
            if (gui == null || gui.Theme == null) return;

            if (!_tutorialReviewHooked && gui.Settings != null)
            {
                gui.Settings.OnReviewTutorialRequested += () => _tutorial?.OpenSummaryOnly();
                _tutorialReviewHooked = true;
            }

            if (_tutorial == null)
                _tutorial = GameplayTutorialOverlay.Ensure(gameObject, gui.Theme, Session);
            else
                _tutorial.BindSession(Session);
        }

        private void TickGameplayTutorial(bool openedInteractable)
        {
            if (_tutorial == null) EnsureGameplayTutorial();
            if (_tutorial == null) return;

            bool dialogueOpen = Session != null && Session.Chapter01 != null && Session.Chapter01.HasActiveDialogue
                && FindFirstObjectByType<ExclusiveUISuiteController>() != null; // só espera o diálogo se a UI dele existir nesta sessão
            bool firstMap = SceneKind == KharDunSceneKind.CenarioA_CrateraDaNave;
            bool earlyCombatWon = Session != null && Session.Chapter01 != null && Session.Chapter01.Battle1Won;
            _tutorial.TryAutoStart(Session?.Journey, firstMap, dialogueOpen, earlyCombatWon);

            if (!_tutorial.IsVisible) return;
            // Clique no "Próximo"/"Pular" do cartão não conta como ataque do passo "Atacar".
            bool leftClick = UIInputBlocker.WorldLeftPressedThisFrame();
            if (leftClick && _worldCombat != null && (_worldCombat.HasLiveTarget || _worldCombat.HoveredEnemyThisFrame))
                _tutorial.Notify(GameplayTutorialAction.Attack);
            if (openedInteractable)
                _tutorial.Notify(GameplayTutorialAction.Interact);
        }

        private void EnsureHudAndModals()
        {
            var e = EnsureHudAndModalsCore(false);
            while (e.MoveNext()) { }
        }

        /// <summary>Mesma montagem do HUD; fatiada (t563u) cede um frame entre as partes, sob o loading.</summary>
        private IEnumerator EnsureHudAndModalsCore(bool sliced)
        {
            if (_dwarfShopPanel == null)
                _dwarfShopPanel = gameObject.GetComponent<KoorDwarfShopPanel>() ?? gameObject.AddComponent<KoorDwarfShopPanel>();
            { InitStep("hud.shop"); if (sliced) { yield return null; _initSw.Restart(); } }
            if (_saveSlotsPanel == null)
                _saveSlotsPanel = gameObject.GetComponent<SaveSlotsModalPanel>() ?? gameObject.AddComponent<SaveSlotsModalPanel>();
            { InitStep("hud.saves"); if (sliced) { yield return null; _initSw.Restart(); } }

            if (_toastText != null) yield break;
            Font font = PlanetDiscover.Presentation.Party.PartyUiKit.BodyFont;

            var cGo = new GameObject("KharDunPhase1HudCanvas");
            cGo.transform.SetParent(transform, false);
            var canvas = cGo.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 100;
            if (cGo.GetComponent<GraphicRaycaster>() == null) cGo.AddComponent<GraphicRaycaster>();
            _hudCanvasRoot = cGo.transform;
            var scaler = cGo.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.5f;

            // A missão principal (ActiveObjectiveText) agora vive só no cartão
            // "Crônicas de ANU" sob o minimapa (HudQuestTrackerCard). Sem faixa solta no topo.
            _objectiveText = null;

            // Notificacao limpa sem borda, fundo levemente escuro, ancorada logo acima da barra de XP inferior esquerda.
            var toastGo = new GameObject("ToastText", typeof(RectTransform));
            toastGo.transform.SetParent(cGo.transform, false);
            var toastRt = (RectTransform)toastGo.transform;
            toastRt.anchorMin = new Vector2(0f, 0f);
            toastRt.anchorMax = new Vector2(0f, 0f);
            toastRt.pivot = new Vector2(0f, 0f);
            float canvasWidth = cGo.transform is RectTransform cRt && cRt.rect.width > 1f ? cRt.rect.width : 1920f;
            float expWidth = CosmicExpBarView.ComputeResponsiveWidth(canvasWidth);
            float toastW = HudNoticeLayoutRules.ComputeNoticeWidth(expWidth);
            float toastH = Mathf.Max(HudNoticeLayoutRules.NoticeHeight, 44f);
            toastRt.anchoredPosition = new Vector2(HudNoticeLayoutRules.BottomLeftMarginX, HudNoticeLayoutRules.AnchorBottomY);
            toastRt.sizeDelta = new Vector2(toastW, toastH);
            _toastRootGo = toastGo;
            _toastBg = toastGo.AddComponent<Image>();
            _toastBg.color = new Color(
                HudNoticeLayoutRules.BackdropR / 255f,
                HudNoticeLayoutRules.BackdropG / 255f,
                HudNoticeLayoutRules.BackdropB / 255f,
                HudNoticeLayoutRules.TranslucentBackdropAlpha);
            _toastBg.raycastTarget = false;
            _toastCanvasGroup = toastGo.AddComponent<CanvasGroup>();
            _toastCanvasGroup.blocksRaycasts = false;
            _toastCanvasGroup.interactable = false;
            _toastCanvasGroup.alpha = 0f;
            var toastInnerGo = new GameObject("ToastInner", typeof(RectTransform));
            toastInnerGo.transform.SetParent(toastGo.transform, false);
            var toastHost = (RectTransform)toastInnerGo.transform;
            toastHost.anchorMin = Vector2.zero;
            toastHost.anchorMax = Vector2.one;
            toastHost.offsetMin = Vector2.zero;
            toastHost.offsetMax = Vector2.zero;
            _toastText = CreateHudText(toastHost, "Toast", "", PartyUiKit.BodyFont, 14, Color.white, Vector2.zero);
            var toastTextRt = (RectTransform)_toastText.transform;
            toastTextRt.anchorMin = Vector2.zero;
            toastTextRt.anchorMax = Vector2.one;
            toastTextRt.offsetMin = new Vector2(12f, 4f);
            toastTextRt.offsetMax = new Vector2(-12f, -4f);
            _toastText.fontSize = 14;
            _toastText.resizeTextForBestFit = true;
            _toastText.resizeTextMinSize = 11;
            _toastText.resizeTextMaxSize = 14;
            _toastText.alignment = TextAnchor.MiddleLeft;
            _toastText.horizontalOverflow = HorizontalWrapMode.Wrap;
            _toastText.verticalOverflow = VerticalWrapMode.Overflow;
            _toastText.raycastTarget = false;
            var toastShadow = _toastText.GetComponent<Shadow>() ?? _toastText.gameObject.AddComponent<Shadow>();
            toastShadow.effectColor = new Color(0f, 0f, 0f, HudNoticeLayoutRules.TextShadowAlpha);
            toastShadow.effectDistance = new Vector2(HudNoticeLayoutRules.TextShadowOffsetX, HudNoticeLayoutRules.TextShadowOffsetY);
            toastGo.SetActive(false);
            { InitStep("hud.canvas"); if (sliced) { yield return null; _initSw.Restart(); } }

            // A faixa solta de prompt [F] / dicas de controle foi removida:
            // a interação passa a ser o prompt flutuante no mundo (feat/interact-prompt-rebind).
            _promptText = null;

            // HUD Unificado de Vitais (HP/MP/EXP), Classe Ativa, Soberanos e Barra Exclusiva das Skills da Classe
            var compactHud = gameObject.GetComponent<CompactSceneVitalsAndClassBarHud>()
                ?? gameObject.AddComponent<CompactSceneVitalsAndClassBarHud>();
            if (sliced) { var vi = compactHud.InitializeSliced(cGo.transform, Session, font, showSkillSlots: true); while (vi.MoveNext()) { yield return vi.Current; _initSw.Restart(); } }
            else compactHud.Initialize(cGo.transform, Session, font, showSkillSlots: true);
            { InitStep("hud.vitals"); if (sliced) { yield return null; _initSw.Restart(); } }
            LootFeedOverlay.Ensure();
            LowHpBloodOverlay.Ensure().BindSession(Session);
            { InitStep("hud.lootfeed"); if (sliced) { yield return null; _initSw.Restart(); } }
            if (sliced) { var rr = EnsureRightRailHudCore(cGo.transform, font, true); while (rr.MoveNext()) yield return rr.Current; }
            else EnsureRightRailHud(cGo.transform, font); // minimapa + dock de itens + loot no trilho direito
            BindOpenFrontierMinimapSource();
            InitStep("hud.rail");
        }

        public static void ResolveToastVisualPalette(string msg, out Color accent, out Color textColor)
        {
            string s = msg ?? "";
            if (s.IndexOf("ERRADA", StringComparison.OrdinalIgnoreCase) >= 0
                || s.IndexOf("vermelho", StringComparison.OrdinalIgnoreCase) >= 0
                || s.IndexOf("MORREU", StringComparison.OrdinalIgnoreCase) >= 0
                || s.IndexOf("DESMORONANDO", StringComparison.OrdinalIgnoreCase) >= 0)
            {
                accent = GlobalCosmicChatTheme.BossAccentCrimson;
                textColor = new Color(1f, 0.88f, 0.90f, 1f);
                return;
            }
            if (s.IndexOf("verde", StringComparison.OrdinalIgnoreCase) >= 0
                || s.IndexOf("ENIGMA RESOLVIDO", StringComparison.OrdinalIgnoreCase) >= 0
                || s.IndexOf("Ponte de Cristal", StringComparison.OrdinalIgnoreCase) >= 0
                || s.IndexOf("CONCLUÍDA", StringComparison.OrdinalIgnoreCase) >= 0)
            {
                accent = new Color(0.28f, 0.96f, 0.68f, 1f);
                textColor = new Color(0.88f, 1f, 0.94f, 1f);
                return;
            }
            if (s.IndexOf("Valerius", StringComparison.OrdinalIgnoreCase) >= 0
                || s.IndexOf("O ANÃO", StringComparison.OrdinalIgnoreCase) >= 0
                || s.IndexOf("Gurim", StringComparison.OrdinalIgnoreCase) >= 0
                || s.IndexOf("Pilar aceso", StringComparison.OrdinalIgnoreCase) >= 0
                || IsDwarfAfterTalkToast(s))
            {
                accent = GlobalCosmicChatTheme.MentorAccentGold;
                textColor = new Color(1f, 0.95f, 0.82f, 1f);
                return;
            }
            accent = GlobalCosmicChatTheme.HeroAccentCyan;
            textColor = GlobalCosmicChatTheme.BodyWhiteText;
        }

        private static bool IsDwarfAfterTalkToast(string msg)
        {
            if (string.IsNullOrEmpty(msg)) return false;
            return string.Equals(msg, KoorDwarfEvacuationDialogueCatalog.GetAfterTalkToast(GameLanguage.BR), StringComparison.Ordinal)
                || string.Equals(msg, KoorDwarfEvacuationDialogueCatalog.GetAfterTalkToast(GameLanguage.PT), StringComparison.Ordinal)
                || string.Equals(msg, KoorDwarfEvacuationDialogueCatalog.GetAfterTalkToast(GameLanguage.EN), StringComparison.Ordinal)
                || string.Equals(msg, KoorDwarfEvacuationDialogueCatalog.GetAfterTalkToast(GameLanguage.FR), StringComparison.Ordinal)
                || string.Equals(msg, KoorDwarfEvacuationDialogueCatalog.GetAfterTalkToast(GameLanguage.AL), StringComparison.Ordinal)
                || string.Equals(msg, KoorDwarfEvacuationDialogueCatalog.GetAfterTalkToast(GameLanguage.CH), StringComparison.Ordinal)
                || string.Equals(msg, KoorDwarfEvacuationDialogueCatalog.GetAfterTalkToast(GameLanguage.AR), StringComparison.Ordinal);
        }

        private void ShowToast(string msg)
        {
            if (CombatHitAnnouncement.ShouldSuppressToast(msg))
                return;
            if (_toastText != null)
            {
                ResolveToastVisualPalette(msg, out var accent, out _);
                var softTextColor = Color.Lerp(Color.white, accent, 0.35f);
                softTextColor.a = 1f;
                _toastText.text = msg;
                _toastText.color = softTextColor;
                if (_toastBg != null)
                {
                    _toastBg.color = new Color(
                        HudNoticeLayoutRules.BackdropR / 255f,
                        HudNoticeLayoutRules.BackdropG / 255f,
                        HudNoticeLayoutRules.BackdropB / 255f,
                        HudNoticeLayoutRules.TranslucentBackdropAlpha);
                    _toastBg.raycastTarget = false;
                }
                _toastFade = Application.isPlaying ? 0f : 1f;
                if (_toastCanvasGroup != null)
                    _toastCanvasGroup.alpha = Application.isPlaying ? 0f : 0.96f;
                var rootGo = _toastRootGo != null
                    ? _toastRootGo
                    : (_toastText.transform.parent != null && _toastText.transform.parent.parent != null
                        ? _toastText.transform.parent.parent.gameObject
                        : null);
                if (rootGo != null)
                {
                    UpdateToastTopOffset();
                    rootGo.SetActive(true); // ToastText root (host -> inner -> text)
                    IsAnyToastVisible = true;
                }
            }
            _toastTimer = 4.5f;
            PlanetDiscover.Presentation.Audio.SfxBus.RaiseToast(msg); // ui/error · notification · quest_complete (SfxEventRouter)
        }

        private void UpdateToastTopOffset()
        {
            var rootGo = _toastRootGo != null
                ? _toastRootGo
                : (_toastText != null && _toastText.transform.parent != null && _toastText.transform.parent.parent != null
                    ? _toastText.transform.parent.parent.gameObject
                    : null);
            if (rootGo == null) return;
            var rt = rootGo.transform as RectTransform;
            if (rt == null) return;
            float canvasWidth = _hudCanvasRoot is RectTransform cRt && cRt.rect.width > 1f ? cRt.rect.width : 1920f;
            float expWidth = CosmicExpBarView.ComputeResponsiveWidth(canvasWidth);
            float w = HudNoticeLayoutRules.ComputeNoticeWidth(expWidth);
            float h = Mathf.Max(HudNoticeLayoutRules.NoticeHeight, 44f);
            var targetAnchor = new Vector2(0f, 0f);
            var targetPos = new Vector2(HudNoticeLayoutRules.BottomLeftMarginX, HudNoticeLayoutRules.AnchorBottomY);
            var targetSize = new Vector2(w, h);
            if (rt.anchorMin != targetAnchor) rt.anchorMin = targetAnchor;
            if (rt.anchorMax != targetAnchor) rt.anchorMax = targetAnchor;
            if (rt.pivot != targetAnchor) rt.pivot = targetAnchor;
            if ((rt.anchoredPosition - targetPos).sqrMagnitude > 0.25f) rt.anchoredPosition = targetPos;
            if ((rt.sizeDelta - targetSize).sqrMagnitude > 0.25f) rt.sizeDelta = targetSize;
        }

        private static Text CreateHudText(Transform parent, string name, string content, Font font, int size, Color col, Vector2 dims)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var rt = go.AddComponent<RectTransform>();
            rt.sizeDelta = dims;
            var t = go.AddComponent<Text>();
            t.text = content;
            t.font = font;
            t.fontSize = size;
            t.fontStyle = FontStyle.Bold;
            t.alignment = TextAnchor.MiddleCenter;
            t.color = col;
            t.raycastTarget = false;
            var sh = go.AddComponent<Shadow>();
            sh.effectColor = new Color(0f, 0f, 0f, 0.90f);
            sh.effectDistance = new Vector2(1f, -1f);
            return t;
        }

        private static void StretchHudText(Text t)
        {
            if (t == null) return;
            var rt = (RectTransform)t.transform;
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;
            t.horizontalOverflow = HorizontalWrapMode.Wrap;
            t.verticalOverflow = VerticalWrapMode.Overflow;
            t.resizeTextForBestFit = true;
            t.resizeTextMinSize = 12;
            t.resizeTextMaxSize = t.fontSize;
        }

        // Nomes exibidos ao jogador vêm do Bestiário (MonsterBestiaryCodex.Name) — nunca o id interno do socket.
        private string ResolveEncounterSpecies()
        {
            return SceneKind == KharDunSceneKind.CenarioC_CidadeDoKoorEColosso
                ? "khardun_scout_strong"
                : "khardun_scout_weak";
        }

        private static string ResolveEncounterDisplayName(string speciesId)
        {
            var entry = MonsterBestiaryCodex.GetMonster(speciesId);
            return entry != null && !string.IsNullOrWhiteSpace(entry.Name) ? entry.Name : "Patrulha da Horda de Khar-Dûn";
        }

        private string ResolveMiniBossDisplayName()
        {
            return SceneKind == KharDunSceneKind.CenarioC_CidadeDoKoorEColosso
                ? "Colosso de Pedra da Crosta (GENERAL)"
                : $"{ResolveEncounterDisplayName("khardun_scout_strong")} (GENERAL)";
        }

        private string FormatInteractLabel(string socketName)
        {
            if (string.IsNullOrEmpty(socketName)) return "";
            if (socketName.StartsWith("Socket_Encounter_") || socketName.StartsWith("Socket_MiniBoss_") || socketName.StartsWith("Socket_General_"))
            {
                ResolveSocketEnemy(socketName, out _, out string display, out int level, out _);
                return $"{display} (Lv.{Mathf.Max(1, level)})";
            }
            return FormatSocketLabel(socketName, Session);
        }

        private static string FormatSocketLabel(string socketName, GameSession session = null)
        {
            if (socketName == "Socket_NPC_DwarfMerchant")
            {
                if (session?.CenarioCBossDilemma != null && session.CenarioCBossDilemma.AwaitingDwarfEvacuationTalk)
                    return KoorDwarfEvacuationDialogueCatalog.GetDwarfInteractPromptLabel(GameSettingsManager.CurrentLanguage);
                return "O Anão Comerciante (Cidade do Koor)";
            }
            if (socketName == "Socket_Personagem_Leste") return "Valerius Korr (Recrutar 1º Parceiro)";
            if (socketName == "Socket_Boss_ColossoSubterraneo") return $"BOSS ÚNICO · Colosso Caranguejo Cósmico das Espadas (Lv. {KharDunCenarioCGridData.BossEnemyLevel})";
            if (socketName == "Socket_FloatingCrystal_Pedestal") return "Cristal Flutuante no Pedestal";
            if (socketName == "Socket_FloorInscriptionTablet") return "Placa 'SÍMBOLOS DOS PILARES'";
            if (socketName == "Socket_EntryPortal_FromCenarioB")
            {
                if (session?.CenarioCBossDilemma != null && session.CenarioCBossDilemma.EvacuationCountdownActive)
                    return "SAIR DA CAVERNA AGORA — Voltar ao Cenário B!";
                bool resolved = session?.CenarioCBossDilemma != null &&
                                session.CenarioCBossDilemma.Phase == CenarioCBossSequencePhase.DecisionResolved &&
                                !session.CenarioCBossDilemma.AwaitingDwarfEvacuationTalk;
                return resolved
                    ? "Portal de Retorno — Voltar pelos mapas até a Nave"
                    : "Sair da Caverna — Voltar para o Cenário B";
            }
            if (socketName == "Socket_CollapsingGallery_Korr")
            {
                if (session?.CenarioCBossDilemma != null && session.CenarioCBossDilemma.Phase == CenarioCBossSequencePhase.CavernCollapsingToDoor)
                    return "Porta de Saída da Caverna (Desabando!)";
                if (session?.CenarioCBossDilemma != null && session.CenarioCBossDilemma.DirectExitSealed)
                    return "Galeria Desabada (Saída Bloqueada — Volte pelo Portal!)";
                if (session?.CenarioCBossDilemma != null && session.CenarioCBossDilemma.Phase == CenarioCBossSequencePhase.DecisionResolved)
                    return "Saída Direta — Embarcar na Nave-Mãe";
                return "Galeria Lateral";
            }
            if (IsCampRestSocket(socketName)) return "Acampamento (dormir: restaurar HP e MP)";
            if (socketName.StartsWith("Socket_Checkpoint_")) return "Checkpoint (4 slots de save · caídos levantam com 1 HP)";
            if (socketName.StartsWith("Socket_Chest_")) return "Baú do Tesouro ANU";
            if (socketName.StartsWith("super_chest_", StringComparison.OrdinalIgnoreCase)) return "Super Baú do Tesouro";
            if (socketName == "Socket_FloorInscription_Tablet") return "Placa 'SÍMBOLOS DOS PILARES'";
            if (socketName == "Socket_CrystalPedestal") return "Cristal Flutuante no Pedestal";
            if (socketName.StartsWith("Socket_PuzzlePillar_") || socketName.StartsWith("Socket_Pillar_")) return "Pilar do Enigma";
            if (socketName == "Socket_CrystalBridge") return "Ponte de Cristal";
            if (socketName == "Socket_Portal_ToCenarioC" || socketName == "Socket_HiddenPortal_West") return "Portal Oculto";
            if (socketName == "Socket_CaveEntrance_Arch") return "Entrada da Caverna";
            if (socketName == "Socket_EntryStairs_CenarioB")
            {
                if (session?.CenarioCBossDilemma != null && session.CenarioCBossDilemma.PendingReturnToCrashedShip)
                    return "Voltar para a Cratera da Nave (Cenário A)";
                return "Sair da Caverna — Cratera da Nave (Cenário A)";
            }
            if (socketName == "Dwarf_ReturnByCrashedShip")
                return "O Anão — Falar e Consertar a Nave";
            if (socketName == "Socket_CrashedShip")
            {
                if (session?.CenarioCBossDilemma != null && session.CenarioCBossDilemma.PendingReturnToCrashedShip)
                    return !session.CenarioCBossDilemma.KorrCityAbandoned
                        ? "Nave ANU Acidentada (fale com O Anão ao lado)"
                        : "Nave ANU Acidentada — Embarcar na Nave-Mãe";
                return "Nave ANU Acidentada";
            }
            if (socketName == "Socket_KorrShelter_CriasEFeridos") return "Abrigo das Crias e Feridos de Korr";
            if (socketName == "Socket_MagmaRift_CrystalDrop") return "Fenda de Magma";
            // Nunca exibir id interno: qualquer socket não mapeado vira um rótulo neutro.
            return socketName.StartsWith("Socket_") ? "Objeto" : socketName;
        }
    }
}
