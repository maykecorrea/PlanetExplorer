using System;
using System.Collections.Generic;
using PlanetDiscover.Core.Story;
using UnityEngine;

namespace PlanetDiscover.Presentation
{
    /// <summary>
    /// Controlador 3D oficial dos 2 Tabuleiros do Capítulo I — Khar-Dûn (Terra de Valerius Korr):
    /// - MAPA 1 (`chapter01_map1_khardun_surface.fbx`): Queda da Nave -> Trilha de Destroços
    ///   -> Batalha 1 (3 Batedores Fracos) -> Batalha 2 (4 Batedores Fortes) -> Valerius Korr na Entrada da Caverna.
    /// - MAPA 2 (`chapter01_map2_khardun_cavern.fbx`): Escadaria Iluminada -> Clareira Redonda
    ///   -> Inscrição no Chão -> 4 Pilares de Luz (4 lados, ordem Direita -> Esquerda)
    ///   -> Ponte que surge ao acertar -> Altar do Fragmento 1 (Cristal da Matéria).
    ///
    /// Popula automaticamente todas as âncoras `Anchor_CENARIO_*` com os modelos reais da pasta
    /// `BlenderSource/CENARIO` (convertidos em `Resources/Models/Stage01Props/prop_*.fbx`)
    /// e prepara todos os `Socket_*` para receber os assets dedicados criados pelo usuário.
    /// </summary>
    public sealed class Chapter01KharDunSceneController : MonoBehaviour
    {
        public const string Map1ResourcePath = "Models/Environment/chapter01_map1_khardun_surface";
        public const string Map2ResourcePath = "Models/Environment/chapter01_map2_khardun_cavern";
        public const string CenarioPropPrefix = "Models/Stage01Props/";
        public const string CustomChapter01Prefix = "Models/Chapter01/";

        private static readonly string[] OrangeCrystalCycle =
        {
            "prop_orange_crystal_01", "prop_orange_crystal_02", "prop_orange_crystal_03",
            "prop_orange_crystal_04", "prop_orange_crystal_05", "prop_orange_crystal_06"
        };

        private static readonly Color[] SymbolColors =
        {
            new Color(0.20f, 0.88f, 1.00f), // ArcC ("C") - Ciano
            new Color(1.00f, 0.78f, 0.25f), // DiamondPrism ("◇") - Ouro Solar
            new Color(0.45f, 1.00f, 0.55f), // DestinyArrow ("^^") - Esmeralda
            new Color(0.95f, 0.35f, 0.85f)  // JaggedC ("C*") - Violeta Éter
        };

        private Transform _root;
        private GameObject _map1Root;
        private GameObject _map2Root;

        private readonly Dictionary<string, Transform> _map1Sockets = new Dictionary<string, Transform>(StringComparer.OrdinalIgnoreCase);
        private readonly Dictionary<string, Transform> _map2Sockets = new Dictionary<string, Transform>(StringComparer.OrdinalIgnoreCase);

        private readonly List<GameObject> _battle1VisualEnemies = new List<GameObject>();
        private readonly List<GameObject> _battle2VisualEnemies = new List<GameObject>();
        private GameObject _valeriusGateVisual;
        private GameObject _cavePortalGlow;

        private readonly Transform[] _pillarRotatingBodies = new Transform[4];
        private readonly Renderer[] _pillarTopCrystals = new Renderer[4];
        private readonly TextMesh[] _pillarSymbolLabels = new TextMesh[4];
        private GameObject _lightBridgeRoot;
        private GameObject _fragment1CrystalRoot;
        private float _bridgeFadeProgress;

        private Chapter01MapId _activeMap = Chapter01MapId.None;

        public bool IsMap1Loaded => _map1Root != null;
        public bool IsMap2Loaded => _map2Root != null;
        public int Map1SocketCount => _map1Sockets.Count;
        public int Map2SocketCount => _map2Sockets.Count;
        public Chapter01MapId ActiveMap => _activeMap;

        public void EnsureRoot(Transform parent)
        {
            if (_root == null)
            {
                var existing = parent != null ? parent.Find("Chapter01KharDunRoot") : null;
                _root = existing != null ? existing : new GameObject("Chapter01KharDunRoot").transform;
                if (parent != null && _root.parent != parent)
                    _root.SetParent(parent, false);
            }
        }

        public void SyncWithState(Chapter01KharDunState state, bool visible)
        {
            EnsureRoot(transform);
            if (!visible || state == null || !state.IsActive || state.CurrentMap == Chapter01MapId.None)
            {
                _activeMap = Chapter01MapId.None;
                if (_root != null) _root.gameObject.SetActive(false);
                return;
            }

            _root.gameObject.SetActive(true);
            _activeMap = state.CurrentMap;

            if (_activeMap == Chapter01MapId.Map1_KharDunSurface)
            {
                EnsureMap1Loaded();
                if (_map1Root != null) _map1Root.SetActive(true);
                if (_map2Root != null) _map2Root.SetActive(false);
                SyncMap1DynamicEntities(state);
            }
            else if (_activeMap == Chapter01MapId.Map2_KharDunCavern)
            {
                EnsureMap2Loaded();
                if (_map1Root != null) _map1Root.SetActive(false);
                if (_map2Root != null) _map2Root.SetActive(true);
                SyncMap2PuzzleEntities(state);
            }
        }

        public void UpdateAnimations(Chapter01KharDunState state, float dt)
        {
            if (_root == null || !_root.gameObject.activeInHierarchy || state == null || !state.IsActive)
                return;

            if (_activeMap == Chapter01MapId.Map2_KharDunCavern)
            {
                // Rotação suave dos 4 Pilares de Luz para a face selecionada
                for (int i = 0; i < 4; i++)
                {
                    if (_pillarRotatingBodies[i] == null) continue;
                    int faceIdx = (state.PillarFaces != null && state.PillarFaces.Length == 4) ? state.PillarFaces[i] : 0;
                    Quaternion targetRot = Quaternion.Euler(0f, faceIdx * 90f, 0f);
                    _pillarRotatingBodies[i].localRotation = Quaternion.Slerp(_pillarRotatingBodies[i].localRotation, targetRot, Mathf.Clamp01(dt * 8f));
                }

                // Materialização animada da Ponte de Luz sobre o abismo
                if (_lightBridgeRoot != null)
                {
                    bool shouldShow = state.LightBridgeMaterialized;
                    if (shouldShow)
                    {
                        if (!_lightBridgeRoot.activeSelf) _lightBridgeRoot.SetActive(true);
                        _bridgeFadeProgress = Mathf.Min(1f, _bridgeFadeProgress + dt * 1.4f);
                        _lightBridgeRoot.transform.localScale = new Vector3(1f, 1f, Mathf.Max(0.05f, _bridgeFadeProgress));
                    }
                    else
                    {
                        _bridgeFadeProgress = 0f;
                        if (_lightBridgeRoot.activeSelf) _lightBridgeRoot.SetActive(false);
                    }
                }

                // Rotação e flutuação do Fragmento 1 (Cristal da Matéria)
                if (_fragment1CrystalRoot != null)
                {
                    _fragment1CrystalRoot.SetActive(!state.Fragment1Collected);
                    if (!state.Fragment1Collected)
                    {
                        _fragment1CrystalRoot.transform.Rotate(0f, dt * 52f, 0f, Space.Self);
                        float bob = Mathf.Sin(Time.time * 2.2f) * 0.22f;
                        _fragment1CrystalRoot.transform.localPosition = new Vector3(0f, 1.45f + bob, 0f);
                    }
                }
            }
        }

        public bool EnsureMap1Loaded()
        {
            if (_map1Root != null) return true;
            EnsureRoot(transform);

            var prefab = Resources.Load<GameObject>(Map1ResourcePath);
            if (prefab == null) return false;

            _map1Root = Instantiate(prefab, _root);
            _map1Root.name = "Chapter01_Map1_KharDunSurface_3D";
            _map1Root.transform.localPosition = Vector3.zero;
            _map1Root.transform.localRotation = Quaternion.identity;
            _map1Root.transform.localScale = Vector3.one;

            StripColliders(_map1Root);
            AAAVisualMaterialUpgrader.UpgradeInstantiatedModel(_map1Root, "chapter01_map1_khardun_surface");
            IndexSockets(_map1Root, _map1Sockets);
            PopulateMap1CenarioAndStoryAssets();
            return true;
        }

        public bool EnsureMap2Loaded()
        {
            if (_map2Root != null) return true;
            EnsureRoot(transform);

            var prefab = Resources.Load<GameObject>(Map2ResourcePath);
            if (prefab == null) return false;

            _map2Root = Instantiate(prefab, _root);
            _map2Root.name = "Chapter01_Map2_KharDunCavern_3D";
            _map2Root.transform.localPosition = Vector3.zero;
            _map2Root.transform.localRotation = Quaternion.identity;
            _map2Root.transform.localScale = Vector3.one;

            StripColliders(_map2Root);
            AAAVisualMaterialUpgrader.UpgradeInstantiatedModel(_map2Root, "chapter01_map2_khardun_cavern");
            IndexSockets(_map2Root, _map2Sockets);
            PopulateMap2CenarioAndPuzzleAssets();
            return true;
        }

        public bool TryGetMap1Socket(string socketName, out Transform tr) =>
            _map1Sockets.TryGetValue(socketName, out tr) && tr != null;

        public bool TryGetMap2Socket(string socketName, out Transform tr) =>
            _map2Sockets.TryGetValue(socketName, out tr) && tr != null;

        private void PopulateMap1CenarioAndStoryAssets()
        {
            // 1. Assets reais da pasta BlenderSource/CENARIO (convertidos em Stage01Props)
            for (int i = 1; i <= 14; i++)
                MountCenarioProp(_map1Sockets, $"Anchor_CENARIO_Rock_{i:D2}", "prop_basalt_boulder", 1.15f + (i % 3) * 0.25f);

            for (int i = 1; i <= 12; i++)
                MountCenarioProp(_map1Sockets, $"Anchor_CENARIO_OrangeCrystal_{i:D2}", OrangeCrystalCycle[(i - 1) % OrangeCrystalCycle.Length], 1.15f + (i % 2) * 0.30f);

            for (int i = 1; i <= 6; i++)
                MountCenarioProp(_map1Sockets, $"Anchor_CENARIO_DeadTree_{i:D2}", "prop_tree_ancient_dead", 1.05f + (i % 2) * 0.18f);

            MountCenarioProp(_map1Sockets, "Anchor_CENARIO_Platform_01", "prop_cyberpunk_platform", 0.90f);

            // 2. Nave Acidentada (usa modelo custom se o usuário criar, senão reaproveita mothership_droplet_flight inclinada!)
            if (TryGetMap1Socket("Socket_CrashedShip", out var shipSocket))
            {
                var shipPrefab = Resources.Load<GameObject>(CustomChapter01Prefix + "crashed_ship_anu")
                                 ?? Resources.Load<GameObject>("Models/Buildings/mothership_droplet_flight")
                                 ?? Resources.Load<GameObject>("Models/Buildings/base_hub");
                if (shipPrefab != null)
                {
                    var ship = Instantiate(shipPrefab, shipSocket);
                    ship.name = "CrashedShip_ANU";
                    ship.transform.localPosition = new Vector3(0f, 0.35f, 0f);
                    ship.transform.localRotation = Quaternion.Euler(14f, 0f, -22f); // Inclinada no impacto!
                    ship.transform.localScale = Vector3.one * 0.95f;
                    StripColliders(ship);
                    AAAVisualMaterialUpgrader.UpgradeInstantiatedModel(ship, shipPrefab.name);
                }
                AddPointLight(shipSocket, "CrashFireLight", new Vector3(0f, 2.2f, 1.5f), new Color(1.0f, 0.45f, 0.15f), 5.5f, 14f);
            }

            // 3. Disco de Checkpoint de ANU perto da nave
            if (TryGetMap1Socket("Socket_Checkpoint_Crash", out var cpSocket))
            {
                var cpPrefab = Resources.Load<GameObject>(CenarioPropPrefix + "base_checkpoint_anu")
                               ?? Resources.Load<GameObject>("Models/Props/checkpoint_disc_anu");
                if (cpPrefab != null)
                    AttachPrefab(cpSocket, cpPrefab, 0.95f);
                else
                    Debug.LogError($"{InteractableVisualGuard.LogTag} Socket_Checkpoint_Crash sem modelo 3D: nenhum prefab de checkpoint em Resources.");
            }

            // 4. Escombros metálicos ao longo da trilha (modelos 3D reais em Models/KharDun/ ou Models/Chapter01/)
            var customWreckage = Resources.Load<GameObject>(CustomChapter01Prefix + "wreckage_debris")
                                 ?? Resources.Load<GameObject>("Models/KharDun/camp_supplies_khardun")
                                 ?? Resources.Load<GameObject>("Models/KharDun/prop_rock_cluster");
            for (int i = 1; i <= 8; i++)
            {
                if (!TryGetMap1Socket($"Socket_Wreckage_{i:D2}", out var ws)) continue;
                if (customWreckage != null)
                {
                    var inst = AttachPrefab(ws, customWreckage, 0.9f + (i % 3) * 0.2f);
                    if (inst != null) inst.transform.localRotation = Quaternion.Euler(0f, i * 43f, 0f);
                }
                else
                {
                    var hull = CreateSculptedMeshObject($"WreckageDebris_{i:D2}", ws, CreateOctaBlockMesh(),
                        new Vector3(0f, 0.38f, 0f), Quaternion.Euler(12f * (i % 3), i * 33f, -18f),
                        new Vector3(1.5f + (i % 2) * 0.6f, 0.55f, 0.9f + (i % 3) * 0.35f));
                    ApplyEmissiveMat(hull, new Color(0.28f, 0.30f, 0.35f), new Color(0.95f, 0.38f, 0.10f) * 0.25f);
                }
            }

            // 5. Grupo 1 — 3 Batedores Fracos saqueando escombros
            _battle1VisualEnemies.Clear();
            var weakPrefab = Resources.Load<GameObject>(CustomChapter01Prefix + "khardun_scout_weak")
                             ?? Resources.Load<GameObject>("Models/KharDun/khardun_scout_weak")
                             ?? Resources.Load<GameObject>("Models/Monsters/monster_abyssal_eye");
            for (int i = 1; i <= 3; i++)
            {
                if (TryGetMap1Socket($"Socket_Battle1_Enemy_{i:D2}", out var es) && weakPrefab != null)
                    _battle1VisualEnemies.Add(AttachPrefab(es, weakPrefab, 0.92f));
            }

            // 6. Grupo 2 — 4 Batedores Fortes da Horda
            _battle2VisualEnemies.Clear();
            var strongPrefab = Resources.Load<GameObject>(CustomChapter01Prefix + "khardun_scout_strong")
                               ?? Resources.Load<GameObject>("Models/KharDun/khardun_scout_strong")
                               ?? Resources.Load<GameObject>("Models/Monsters/monster_abyssal_paladin");
            for (int i = 1; i <= 4; i++)
            {
                if (TryGetMap1Socket($"Socket_Battle2_Enemy_{i:D2}", out var es) && strongPrefab != null)
                    _battle2VisualEnemies.Add(AttachPrefab(es, strongPrefab, 1.08f));
            }

            // 7. Valerius Korr parado/meditando na Entrada da Caverna (modelo 3D oficial!)
            if (TryGetMap1Socket("Socket_ValeriusKorr_Gate", out var vkSocket))
            {
                var vkPrefab = Resources.Load<GameObject>("Models/Characters/Legendaries/Legendary_02_ValeriusKorr");
                if (vkPrefab != null)
                {
                    _valeriusGateVisual = AttachPrefab(vkSocket, vkPrefab, 1.12f, upgradeMaterials: false);
                    PlanetDiscover.Presentation.Characters.CharacterCelestialEyeFlameVfx.AttachIfEligible(
                        _valeriusGateVisual, "Legendary_02_ValeriusKorr");
                }
                AddPointLight(vkSocket, "ValeriusAuraLight", new Vector3(0f, 2.5f, 0f), new Color(1.0f, 0.68f, 0.25f), 4.2f, 11f);
            }

            // 8. Portal da Caverna (ilumina quando a entrada abre — arco 3D real ou véu prismático esculpido)
            if (TryGetMap1Socket("Socket_CaveEntrance_Portal", out var portalSocket))
            {
                var portalPrefab = Resources.Load<GameObject>("Models/KharDun/cave_entrance_arch_khardun")
                                   ?? Resources.Load<GameObject>("Models/VFX/vfx_wormhole_ring");
                if (portalPrefab != null)
                {
                    _cavePortalGlow = AttachPrefab(portalSocket, portalPrefab, 1.0f);
                    _cavePortalGlow.name = "CaveEntrance_PortalVeil";
                }
                else
                {
                    _cavePortalGlow = CreateSculptedMeshObject("CaveEntrance_PortalVeil", portalSocket, CreateOctaCrystalMesh(),
                        new Vector3(0f, 2.2f, 0f), Quaternion.identity, new Vector3(3.2f, 2.2f, 0.35f));
                    ApplyEmissiveMat(_cavePortalGlow, new Color(0.10f, 0.72f, 0.95f), new Color(0.15f, 0.85f, 1.0f) * 1.6f);
                }
                AddPointLight(portalSocket, "CavePortalLight", new Vector3(0f, 2.5f, -1.0f), new Color(0.20f, 0.85f, 1.0f), 6.0f, 12f);
                if (_cavePortalGlow != null)
                    PlanetDiscover.Presentation.Vfx.EtherealAssetMistAuraController.Attach(
                        _cavePortalGlow, PlanetDiscover.Core.World.EtherealMistTheme.CosmicPortal, 1.10f, 0.88f);
            }
        }

        private void PopulateMap2CenarioAndPuzzleAssets()
        {
            // 1. Assets reais da pasta BlenderSource/CENARIO (rochas, cristais laranja, cogumelos bioluminescentes e plataforma cyberpunk!)
            for (int i = 1; i <= 12; i++)
                MountCenarioProp(_map2Sockets, $"Anchor_CENARIO_CaveRock_{i:D2}", "prop_basalt_boulder", 1.25f + (i % 3) * 0.25f);

            for (int i = 1; i <= 10; i++)
                MountCenarioProp(_map2Sockets, $"Anchor_CENARIO_CaveCrystal_{i:D2}", OrangeCrystalCycle[(i - 1) % OrangeCrystalCycle.Length], 1.05f + (i % 2) * 0.25f);

            for (int i = 1; i <= 8; i++)
                MountCenarioProp(_map2Sockets, $"Anchor_CENARIO_CaveMushroom_{i:D2}", (i % 2 == 1) ? "prop_mushroom_bio_01" : "prop_mushroom_bio_02", 1.10f);

            MountCenarioProp(_map2Sockets, "Anchor_CENARIO_AltarPlatform", "prop_cyberpunk_platform", 1.15f);

            // 2. Iluminação cinematográfica da escadaria escura
            for (int i = 1; i <= 4; i++)
            {
                if (TryGetMap2Socket($"Socket_StairLight_{i:D2}", out var ls))
                    AddPointLight(ls, $"CavernStairLight_{i:D2}", Vector3.zero, new Color(0.35f, 0.75f, 1.0f), 4.0f, 10f);
            }

            // 3. Pista de Inscrição Rúnica no Chão (leitura da DIREITA para a ESQUERDA)
            if (TryGetMap2Socket("Socket_FloorInscription_Clue", out var clueSocket))
            {
                var labelGo = new GameObject("FloorInscription_RuneClueText");
                labelGo.transform.SetParent(clueSocket, false);
                labelGo.transform.localPosition = new Vector3(0f, 0.12f, 0f);
                labelGo.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
                var tm = labelGo.AddComponent<TextMesh>();
                tm.text = "← DIREITA PARA ESQUERDA ←\n[ C*   ^^   ◇   C ]";
                tm.fontSize = 42;
                tm.characterSize = 0.14f;
                tm.anchor = TextAnchor.MiddleCenter;
                tm.alignment = TextAlignment.Center;
                tm.color = new Color(0.35f, 0.92f, 1.0f);
                AddPointLight(clueSocket, "FloorClueLight", new Vector3(0f, 1.6f, 0f), new Color(0.25f, 0.85f, 1.0f), 3.2f, 8f);
            }

            // 4. Os 4 Pilares de Luz (4 lados giratórios — índice 0 = Extrema Direita até 3 = Extrema Esquerda)
            string[] pillarSocketNames =
            {
                "Socket_Pillar_01_Right",
                "Socket_Pillar_02_MidRight",
                "Socket_Pillar_03_MidLeft",
                "Socket_Pillar_04_Left"
            };
            var customPillarPrefab = Resources.Load<GameObject>(CustomChapter01Prefix + "cavern_light_pillar_4sides")
                                     ?? Resources.Load<GameObject>("Models/KharDun/cavern_light_pillar_4sides");
            var crystalBeaconPrefab = Resources.Load<GameObject>("Models/KharDun/prop_crystal_lantern")
                                      ?? Resources.Load<GameObject>("Models/KharDun/cristal_destino_01");
            for (int i = 0; i < 4; i++)
            {
                if (!TryGetMap2Socket(pillarSocketNames[i], out var ps)) continue;

                var rotator = new GameObject($"PillarRotator_{i + 1}").transform;
                rotator.SetParent(ps, false);
                rotator.localPosition = Vector3.zero;
                _pillarRotatingBodies[i] = rotator;

                if (customPillarPrefab != null)
                {
                    AttachPrefab(rotator, customPillarPrefab, 1.0f);
                }
                else
                {
                    // Coluna esculpida de 4 lados com 4 placas rúnicas distintas (malha custom, zero CreatePrimitive)
                    var colMesh = CreateSculptedMeshObject($"PillarColumn_{i + 1}", rotator, CreateOctaBlockMesh(),
                        new Vector3(0f, 1.75f, 0f), Quaternion.identity, new Vector3(1.15f, 3.5f, 1.15f));
                    ApplyEmissiveMat(colMesh, new Color(0.22f, 0.24f, 0.30f), new Color(0.10f, 0.35f, 0.55f) * 0.35f);

                    Vector3[] faceOffsets = { new Vector3(0, 1.85f, -0.60f), new Vector3(0.60f, 1.85f, 0), new Vector3(0, 1.85f, 0.60f), new Vector3(-0.60f, 1.85f, 0) };
                    float[] faceYaws = { 0f, -90f, 180f, 90f };
                    for (int side = 0; side < 4; side++)
                    {
                        var plate = CreateSculptedMeshObject($"PillarPlate_{i + 1}_{side}", rotator, CreateOctaBlockMesh(),
                            faceOffsets[side], Quaternion.Euler(0f, faceYaws[side], 0f), new Vector3(0.68f, 0.92f, 0.08f));
                        ApplyEmissiveMat(plate, SymbolColors[side], SymbolColors[side] * 1.4f);
                    }
                }

                // Cristal de luz real no topo do pilar (FBX prop_crystal_lantern / cristal_destino_01 ou octaedro facetado)
                GameObject crystal;
                if (crystalBeaconPrefab != null)
                {
                    crystal = AttachPrefab(ps, crystalBeaconPrefab, 0.65f);
                    crystal.name = $"PillarTopBeacon_{i + 1}";
                    crystal.transform.localPosition = new Vector3(0f, 3.85f, 0f);
                }
                else
                {
                    crystal = CreateSculptedMeshObject($"PillarTopBeacon_{i + 1}", ps, CreateOctaCrystalMesh(),
                        new Vector3(0f, 3.85f, 0f), Quaternion.identity, new Vector3(0.55f, 0.85f, 0.55f));
                }
                _pillarTopCrystals[i] = crystal.GetComponentInChildren<Renderer>();

                // Rótulo legível do símbolo atual acima do pilar
                var lblGo = new GameObject($"PillarLabel_{i + 1}");
                lblGo.transform.SetParent(ps, false);
                lblGo.transform.localPosition = new Vector3(0f, 4.75f, 0f);
                var tm = lblGo.AddComponent<TextMesh>();
                tm.fontSize = 48;
                tm.characterSize = 0.14f;
                tm.anchor = TextAnchor.MiddleCenter;
                tm.alignment = TextAlignment.Center;
                tm.color = Color.white;
                _pillarSymbolLabels[i] = tm;

                AddPointLight(ps, $"PillarLight_{i + 1}", new Vector3(0f, 3.8f, -0.8f), new Color(0.28f, 0.86f, 1.0f), 3.6f, 9f);
            }

            // 5. Ponte de Luz/Basalto sobre o abismo (carrega o FBX real cavern_crystal_bridge.fbx!)
            if (TryGetMap2Socket("Socket_LightBridge", out var bridgeSocket))
            {
                var customBridge = Resources.Load<GameObject>(CustomChapter01Prefix + "cavern_crystal_bridge")
                                   ?? Resources.Load<GameObject>("Models/KharDun/cavern_crystal_bridge");
                if (customBridge != null)
                {
                    _lightBridgeRoot = AttachPrefab(bridgeSocket, customBridge, 1.0f);
                }
                else
                {
                    _lightBridgeRoot = new GameObject("Cavern_LightBridge_Runtime");
                    _lightBridgeRoot.transform.SetParent(bridgeSocket, false);
                    _lightBridgeRoot.transform.localPosition = Vector3.zero;

                    var deck = CreateSculptedMeshObject("LightBridgeDeck", _lightBridgeRoot.transform, CreateOctaBlockMesh(),
                        new Vector3(0f, -0.06f, 0f), Quaternion.identity, new Vector3(4.2f, 0.24f, 8.8f));
                    ApplyEmissiveMat(deck, new Color(0.20f, 0.82f, 1.0f), new Color(0.25f, 0.88f, 1.0f) * 1.45f);

                    for (int side = -1; side <= 1; side += 2)
                    {
                        var rail = CreateSculptedMeshObject(side < 0 ? "LightBridgeRailL" : "LightBridgeRailR",
                            _lightBridgeRoot.transform, CreateOctaBlockMesh(),
                            new Vector3(side * 2.0f, 0.35f, 0f), Quaternion.identity, new Vector3(0.18f, 0.45f, 8.8f));
                        ApplyEmissiveMat(rail, new Color(0.95f, 0.78f, 0.30f), new Color(1.0f, 0.80f, 0.28f) * 1.2f);
                    }
                }
                _lightBridgeRoot.SetActive(false);
            }

            // 6. Altar do Fragmento 1 — Cristal da Matéria 3D real (cristal_destino_01.fbx) levitando sobre o altar!
            if (TryGetMap2Socket("Socket_Fragment1_Altar", out var altarSocket))
            {
                var crystalCtrl = DestinyCrystalFloating3DController.SpawnCrystalOnAltar(
                    fragmentNumber: 1,
                    parent: altarSocket,
                    localPosition: new Vector3(0f, 1.35f, 0f),
                    uniformScale: 1.08f,
                    addShadowlessLight: true,
                    addAuraMotes: true);
                _fragment1CrystalRoot = crystalCtrl.gameObject;
            }
        }

        private void SyncMap1DynamicEntities(Chapter01KharDunState state)
        {
            for (int i = 0; i < _battle1VisualEnemies.Count; i++)
                if (_battle1VisualEnemies[i] != null)
                    _battle1VisualEnemies[i].SetActive(!state.Battle1Won);

            for (int i = 0; i < _battle2VisualEnemies.Count; i++)
                if (_battle2VisualEnemies[i] != null)
                    _battle2VisualEnemies[i].SetActive(!state.Battle2Won);

            if (_valeriusGateVisual != null)
                _valeriusGateVisual.SetActive(!state.ValeriusRecruited);

            if (_cavePortalGlow != null)
                _cavePortalGlow.SetActive(state.CaveEntranceUnlocked);
        }

        private void SyncMap2PuzzleEntities(Chapter01KharDunState state)
        {
            for (int i = 0; i < 4; i++)
            {
                int faceIdx = (state.PillarFaces != null && state.PillarFaces.Length == 4) ? state.PillarFaces[i] : 0;
                var sym = (CavernPillarSymbol)faceIdx;
                Color c = SymbolColors[Mathf.Clamp(faceIdx, 0, SymbolColors.Length - 1)];
                if (_pillarTopCrystals[i] != null)
                    ApplyEmissiveMat(_pillarTopCrystals[i].gameObject, c, c * (state.PillarPuzzleSolved ? 2.4f : 1.3f));

                if (_pillarSymbolLabels[i] != null)
                {
                    _pillarSymbolLabels[i].text = $"P{i + 1}: {Chapter01KharDunState.GetSymbolGlyph(sym)}";
                    _pillarSymbolLabels[i].color = state.PillarPuzzleSolved ? new Color(1.0f, 0.88f, 0.35f) : c;
                }
            }

            if (_lightBridgeRoot != null && !state.LightBridgeMaterialized)
                _lightBridgeRoot.SetActive(false);

            if (_fragment1CrystalRoot != null)
                _fragment1CrystalRoot.SetActive(!state.Fragment1Collected);
        }

        private void MountCenarioProp(Dictionary<string, Transform> dict, string anchorName, string propId, float scale)
        {
            if (!dict.TryGetValue(anchorName, out var anchor) || anchor == null) return;
            var prefab = Resources.Load<GameObject>(CenarioPropPrefix + propId);
            if (prefab == null) return;
            AttachPrefab(anchor, prefab, scale);
        }

        private static GameObject AttachPrefab(Transform parent, GameObject prefab, float scale, bool upgradeMaterials = true)
        {
            var inst = Instantiate(prefab, parent);
            inst.name = prefab.name;
            inst.transform.localPosition = Vector3.zero;
            inst.transform.localRotation = Quaternion.identity;
            inst.transform.localScale = Vector3.one * scale;
            StripColliders(inst);
            SolidWorldPropColliders.EnsureOnProp(inst);
            if (upgradeMaterials)
                AAAVisualMaterialUpgrader.UpgradeInstantiatedModel(inst, prefab.name);
            return inst;
        }

        private static void IndexSockets(GameObject root, Dictionary<string, Transform> target)
        {
            target.Clear();
            if (root == null) return;
            var all = root.GetComponentsInChildren<Transform>(true);
            for (int i = 0; i < all.Length; i++)
            {
                var tr = all[i];
                if (tr == null || tr == root.transform) continue;
                if (tr.name.StartsWith("Socket_", StringComparison.OrdinalIgnoreCase) ||
                    tr.name.StartsWith("Anchor_", StringComparison.OrdinalIgnoreCase))
                {
                    target[tr.name] = tr;
                }
            }
        }

        private static void AddPointLight(Transform parent, string name, Vector3 localPos, Color color, float intensity, float range)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            var l = go.AddComponent<Light>();
            l.type = LightType.Point;
            l.color = color;
            l.intensity = intensity;
            l.range = range;
            l.shadows = LightShadows.None;
        }

        private static void ApplyEmissiveMat(GameObject go, Color baseColor, Color emissionColor)
        {
            var r = go.GetComponent<Renderer>();
            if (r == null) return;
            var shader = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            var mat = new Material(shader);
            mat.color = baseColor;
            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", baseColor);
            if (mat.HasProperty("_EmissionColor"))
            {
                mat.EnableKeyword("_EMISSION");
                mat.SetColor("_EmissionColor", emissionColor);
            }
            r.sharedMaterial = mat;
        }

        private static void StripColliders(GameObject go)
        {
            if (go == null) return;
            foreach (var col in go.GetComponentsInChildren<Collider>(true))
            {
                if (Application.isPlaying) Destroy(col);
                else DestroyImmediate(col);
            }
        }

        private static GameObject CreateSculptedMeshObject(
            string name, Transform parent, Mesh mesh, Vector3 localPos, Quaternion localRot, Vector3 localScale)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localRotation = localRot;
            go.transform.localScale = localScale;
            var mf = go.AddComponent<MeshFilter>();
            mf.sharedMesh = mesh;
            go.AddComponent<MeshRenderer>();
            return go;
        }

        private static Mesh _cachedBlockMesh;
        private static Mesh _cachedCrystalMesh;

        private static Mesh CreateOctaBlockMesh()
        {
            if (_cachedBlockMesh != null) return _cachedBlockMesh;
            var m = new Mesh { name = "Chapter01_BeveledBlock" };
            m.vertices = new[]
            {
                new Vector3(-0.5f,-0.5f,-0.5f), new Vector3( 0.5f,-0.5f,-0.5f), new Vector3( 0.5f, 0.5f,-0.5f), new Vector3(-0.5f, 0.5f,-0.5f),
                new Vector3(-0.5f,-0.5f, 0.5f), new Vector3( 0.5f,-0.5f, 0.5f), new Vector3( 0.5f, 0.5f, 0.5f), new Vector3(-0.5f, 0.5f, 0.5f)
            };
            m.triangles = new[]
            {
                0,2,1, 0,3,2, 4,5,6, 4,6,7,
                0,1,5, 0,5,4, 2,3,7, 2,7,6,
                0,4,7, 0,7,3, 1,2,6, 1,6,5
            };
            m.RecalculateNormals();
            m.RecalculateBounds();
            _cachedBlockMesh = m;
            return m;
        }

        private static Mesh CreateOctaCrystalMesh()
        {
            if (_cachedCrystalMesh != null) return _cachedCrystalMesh;
            var m = new Mesh { name = "Chapter01_CrystalOctahedron" };
            m.vertices = new[]
            {
                new Vector3(0f,  0.5f, 0f), new Vector3(0f, -0.5f, 0f),
                new Vector3( 0.5f, 0f, 0f), new Vector3(-0.5f, 0f, 0f),
                new Vector3(0f, 0f,  0.5f), new Vector3(0f, 0f, -0.5f)
            };
            m.triangles = new[]
            {
                0,4,2, 0,2,5, 0,5,3, 0,3,4,
                1,2,4, 1,5,2, 1,3,5, 1,4,3
            };
            m.RecalculateNormals();
            m.RecalculateBounds();
            _cachedCrystalMesh = m;
            return m;
        }
    }
}
