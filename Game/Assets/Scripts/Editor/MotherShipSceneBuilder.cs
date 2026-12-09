using System;
using System.Collections.Generic;
using System.IO;
using PlanetDiscover.Core.World;
using PlanetDiscover.Presentation;
using PlanetDiscover.Presentation.UI;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace PlanetDiscover.Editor
{
    /// <summary>
    /// Builder Oficial 3D AAA da Base Principal Pós-Cap. I: NAVE-MÃE DE ANU (3 Níveis Reais WorldGen):
    /// - Gera/atualiza Game/Assets/Scenes/Scene_MotherShip_Base.unity com os 3 modelos 3D reais em Resources/Models/Ship/:
    ///     * Nível 1 (X = -32m): mothership_deck1_cockpit.fbx (Cabine de Controle / Mapa Estelar · FOV V=35.98°)
    ///     * Nível 2 (X =   0m): mothership_deck2_engineroom.fbx (Sala de Máquinas · FOV V=41.56° c/ âncoras embutidas!)
    ///                           + Baía Direita (>>) do Anão com os 3 assets 3D reais em pé nos Anchors:
    ///                             - Balcão 3D (prop_dwarf_merchant_counter.fbx, h=0.98m) com emblema dourado voltado p/ o corredor
    ///                             - O Anão 3D (npc_koor_dwarf_merchant.fbx, h=1.38m) atrás do balcão
    ///                             - Bigorna 3D + Martelo (prop_dwarf_blacksmith_anvil.fbx, h=0.92m) ao lado no nicho direito
    ///                             - Disco Checkpoint Oficial (base_checkpoint_anu.fbx, h=0.55m)
    ///     * Nível 3 (X = +32m): mothership_deck3_quarters.fbx (Dormitórios &amp; Cozinha · Câmera Fixa Reta · FOV V=34.64°)
    /// - Carrega automaticamente os manifestos PBR completos (*_materials.json) em Resources/Textures/Ship/Rooms/
    ///   preservando cores sólidas, metais, vidro ciano transparente do Reator (BLEND) e emissões!
    /// </summary>
    public static class MotherShipSceneBuilder
    {
        public const string ScenePath = "Assets/Scenes/Scene_MotherShip_Base.unity";
        private const string MaterialsDir = "Assets/Resources/Materials/Ship";
        private const string RoomMaterialsDir = "Assets/Resources/Materials/Ship/Rooms";

        private const string Deck1ModelResource = "Models/Ship/mothership_deck1_cockpit";
        private const string Deck2ModelResource = "Models/Ship/mothership_deck2_engineroom";
        private const string Deck3ModelResource = "Models/Ship/mothership_deck3_quarters";

        [Serializable]
        private sealed class RoomMaterialManifestEntry
        {
            public int index;
            public string name;
            public string materialName;
            public string originalName;
            public string albedo;
            public string normal;
            public string emissive;
            public string metallicMap;
            public float[] baseColor;
            public float metallic;
            public float smoothness;
            public float alpha;
            public string blendMode;
            public float[] emissionColor;
            public float emissionStrength;
        }

        [Serializable]
        private sealed class RoomMaterialManifestDocument
        {
            public string roomKey;
            public int materialCount;
            public float camera_fov_horizontal_deg;
            public float camera_fov_vertical_deg_16_9;
            public float floor_y_unity;
            public RoomMaterialManifestEntry[] items;
        }

        [MenuItem("Planet Discover/Scenes/Build MotherShip 3-Level Base Scene")]
        public static void BuildMotherShipSceneMenu()
        {
            BuildMotherShipSceneInternal();
        }

        public static void BuildMotherShipSceneBatch()
        {
            BuildMotherShipSceneInternal();
            Debug.Log("[MotherShipSceneBuilder] BUILD_MOTHERSHIP_OK");
            if (Application.isBatchMode)
                EditorApplication.Exit(0);
        }

        public static void BuildMotherShipSceneInternal()
        {
            Directory.CreateDirectory(MaterialsDir);
            Directory.CreateDirectory(RoomMaterialsDir);

            ConfigureFerreiro2DTexturesAlpha();
            ConfigureRoomNormalMaps();

            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            // Iluminação e Atmosfera da Nave-Mãe
            RenderSettings.ambientMode = AmbientMode.Flat;
            RenderSettings.ambientLight = new Color(0.26f, 0.28f, 0.34f);

            var matFloorObsidian = GetOrCreateUrpMat("Ship_Floor_Obsidian", new Color(0.11f, 0.13f, 0.17f), 0.55f, 0.68f);
            var matCyanGlow = GetOrCreateUrpMat("Ship_Cyan_Glow", new Color(0.15f, 0.85f, 0.96f), 0.15f, 0.85f, new Color(0.20f, 1.35f, 1.60f));
            var matCounterPbr = GetOrCreateShipPropPbrMat("Ship_DwarfCounter_PBR", "Textures/Ship/prop_dwarf_merchant_counter");
            var matAnvilPbr = GetOrCreateShipPropPbrMat("Ship_DwarfAnvil_PBR", "Textures/Ship/prop_dwarf_blacksmith_anvil");
            var matDwarfPbr = GetOrCreateShipPropPbrMat("Ship_DwarfNpc_PBR", "Textures/KharDun/npc_koor_dwarf_merchant");

            // Câmera principal (calibrada para FOV vertical real 16:9!)
            var camGo = new GameObject("Main Camera");
            camGo.tag = "MainCamera";
            var cam = camGo.AddComponent<Camera>();
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.03f, 0.04f, 0.08f, 1f);
            cam.fieldOfView = MotherShipInteriorGridData.Deck2VerticalFov;
            camGo.AddComponent<AudioListener>();
            var urpCam = camGo.AddComponent<UniversalAdditionalCameraData>();
            urpCam.renderPostProcessing = true;
            camGo.transform.position = new Vector3(0.82f, 2.05f, 16.0f);
            camGo.transform.LookAt(new Vector3(-0.88f, 1.55f, 4.0f), Vector3.up);

            // EventSystem 100% Input System (activeInputHandler = 1). NewScene é vazia, então o Ensure cria o único.
            UguiEventSystemBootstrap.Ensure();

            var dirLightGo = new GameObject("ShipDirectionalFill");
            var dl = dirLightGo.AddComponent<Light>();
            dl.type = LightType.Directional;
            dl.intensity = 1.05f;
            dl.color = new Color(0.95f, 0.93f, 0.88f);
            dl.shadows = LightShadows.Soft;
            dirLightGo.transform.rotation = Quaternion.Euler(52f, -25f, 0f);

            // =========================================================================
            // 1. NÍVEL 1 — CABINE DE CONTROLE / COCKPIT (X = -32m)
            // =========================================================================
            var deck1 = new GameObject("Deck1_Cockpit_Bridge");
            float d1X = MotherShipInteriorGridData.Deck1OffsetX;
            var deck1Room = InstantiateRealShipRoom(Deck1ModelResource, "mothership_deck1_cockpit", deck1.transform, new Vector3(d1X, 0f, 0f), out float fov1);
            if (deck1Room == null)
                CreateBox("Deck1_Floor_Fallback", deck1.transform, new Vector3(d1X, -0.15f, 0f), new Vector3(16.5f, 0.3f, 18.5f), matFloorObsidian);
            AddPointLight("Deck1_StarMapLight", deck1.transform, new Vector3(d1X, 3.6f, 0.0f), new Color(0.65f, 0.92f, 1.0f), 7.0f, 18f);
            AddPointLight("Deck1_HelmLight", deck1.transform, new Vector3(d1X + 4.0f, 3.2f, -1.0f), new Color(0.85f, 0.92f, 1.0f), 5.5f, 16f);

            // =========================================================================
            // 2. NÍVEL 2 — SALA DE MÁQUINAS & BAÍA DIREITA DO ANÃO FERREIRO (X = 0m)
            // =========================================================================
            var deck2 = new GameObject("Deck2_EngineRoom_And_DwarfBay");
            var deck2Room = InstantiateRealShipRoom(Deck2ModelResource, "mothership_deck2_engineroom", deck2.transform, Vector3.zero, out float fov2);
            if (deck2Room == null)
            {
                CreateBox("Deck2_MainFloor_Fallback", deck2.transform, new Vector3(0f, -0.15f, 0f), new Vector3(10.8f, 0.3f, 32.5f), matFloorObsidian);
                CreateBox("Deck2_Reactor_Fallback", deck2.transform, new Vector3(0f, 2.5f, 1.4f), new Vector3(3.2f, 5.0f, 3.2f), matCyanGlow);
            }
            AddPointLight("Deck2_ReactorCyanLight", deck2.transform, new Vector3(0f, 4.5f, 4.0f), new Color(0.35f, 0.90f, 1.0f), 9.0f, 20f);
            AddPointLight("Deck2_HallAmbientLight", deck2.transform, new Vector3(0f, 4.2f, 10.5f), new Color(0.95f, 0.90f, 0.85f), 6.5f, 18f);

            // =========================================================================
            // 3. NÍVEL 3 — DORMITÓRIOS & COZINHA DA TRIPULAÇÃO (X = +32m)
            // =========================================================================
            var deck3 = new GameObject("Deck3_Kitchen_And_CrewQuarters");
            float d3X = MotherShipInteriorGridData.Deck3OffsetX;
            var deck3Room = InstantiateRealShipRoom(Deck3ModelResource, "mothership_deck3_quarters", deck3.transform, new Vector3(d3X, 0f, 0f), out float fov3);
            if (deck3Room == null)
                CreateBox("Deck3_Floor_Fallback", deck3.transform, new Vector3(d3X, -0.15f, 0f), new Vector3(11.3f, 0.3f, 25.0f), matFloorObsidian);
            AddPointLight("Deck3_WarmLoungeLight", deck3.transform, new Vector3(d3X, 4.6f, 2.0f), new Color(1.0f, 0.88f, 0.72f), 8.0f, 18f);
            AddPointLight("Deck3_BackCorridorLight", deck3.transform, new Vector3(d3X, 4.6f, -4.0f), new Color(1.0f, 0.86f, 0.68f), 7.0f, 18f);

            // =========================================================================
            // 4. POPULAÇÃO DOS SOCKETS OFICIAIS NOS 3 DECKS + FERREIRO EM PÉ NO NICHO >>
            // =========================================================================
            var socketsRoot = new GameObject("MotherShip_OfficialSockets");
            var dwarfBayGroup = new GameObject("DwarfWorkshop_ConditionalGroup");
            dwarfBayGroup.transform.SetParent(deck2.transform, false);

            var sockets = MotherShipInteriorGridData.GetAllSockets();
            int placedReal3D = 0;

            foreach (var s in sockets)
            {
                Transform parent = s.RequiresDwarfRescued ? dwarfBayGroup.transform : socketsRoot.transform;
                var socketGo = new GameObject(s.SocketId);
                socketGo.transform.SetParent(parent, false);

                // Busca âncora embutida no FBX correspondente ao Deck (Deck 1, Deck 2 ou Deck 3!)
                Transform embeddedAnchor = ResolveEmbeddedAnchorForSocket(deck1Room, deck2Room, deck3Room, s.SocketId);
                if (embeddedAnchor != null)
                {
                    socketGo.transform.position = embeddedAnchor.position;
                    // SEMPRE rotação estritamente em pé (Y-up); nunca copia pitch +90° de Empty exportado com bake_space_transform!
                    socketGo.transform.rotation = Quaternion.Euler(0f, s.YawDegrees, 0f);
                }
                else
                {
                    socketGo.transform.position = new Vector3(s.X, s.Y, s.Z);
                    socketGo.transform.rotation = Quaternion.Euler(0f, s.YawDegrees, 0f);
                }

                // Luz quente dedicada sobre o nicho do Ferreiro no canto direito >>
                if (s.SocketId == "Socket_L2_DwarfCounter3D")
                {
                    AddPointLight("Deck2_DwarfAlcoveWarmLight", dwarfBayGroup.transform,
                        socketGo.transform.position + Vector3.up * 2.1f, new Color(1.0f, 0.80f, 0.48f), 7.5f, 10f);
                }

                if (!string.IsNullOrEmpty(s.ResourcePath))
                {
                    var prefab = Resources.Load<GameObject>(s.ResourcePath);
                    if (prefab != null)
                    {
                        var inst = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
                        if (inst == null) inst = UnityEngine.Object.Instantiate(prefab);
                        inst.name = $"{s.SocketId}_Model3D";
                        inst.transform.SetParent(socketGo.transform, false);
                        inst.transform.localPosition = Vector3.zero;
                        inst.transform.localRotation = Quaternion.identity;

                        float targetH = ResolvePropTargetHeight(s.SocketId);
                        if (targetH > 0.05f)
                            ScaleAndGroundToLocalZero(inst, targetH);
                        // O FBX do checkpoint chega deitado (altura no eixo Z): põe em pé, na altura final, apoiado no chão.
                        if (s.SocketId == "Socket_L2_ShipCheckpoint")
                            PlanetDiscover.Presentation.ShipAlive.MotherShipAliveFx.FixCheckpointUpright(inst, PlanetDiscover.Presentation.ShipAlive.MotherShipAliveFx.CheckpointUprightHeight);

                        if (s.SocketId == "Socket_L2_DwarfCounter3D" && matCounterPbr != null)
                            ApplyMaterialToAllRenderers(inst, matCounterPbr);
                        else if (s.SocketId == "Socket_L2_DwarfAnvil3D" && matAnvilPbr != null)
                            ApplyMaterialToAllRenderers(inst, matAnvilPbr);
                        else if (s.SocketId == "Socket_L2_DwarfNpc3D" && matDwarfPbr != null)
                            ApplyMaterialToAllRenderers(inst, matDwarfPbr);

                        placedReal3D++;
                    }
                    else
                    {
                        Debug.LogWarning($"[MotherShipSceneBuilder] Asset 3D pendente para {s.SocketId}: Resources/{s.ResourcePath}");
                    }
                }
            }

            // =========================================================================
            // 5. CONTROLADOR RUNTIME + UI TOOLKIT HOST + CÂMERAS FIXAS POR ANDAR
            // =========================================================================
            var ctrlGo = new GameObject("MotherShip_InteriorRuntimeController");
            var shipCtrl = ctrlGo.AddComponent<MotherShipInteriorRuntimeController>();
            ctrlGo.AddComponent<UIThemeAndPanelManager>();
            ctrlGo.AddComponent<DwarfMerchantAndBlacksmithModal>();
            ctrlGo.AddComponent<SaveSlotsModalPanel>();
            ctrlGo.AddComponent<CheckpointBannerUI>();

            shipCtrl.ShipCamera = cam;
            shipCtrl.ActiveDeck = MotherShipDeckLevel.Level2_EngineRoom;
            shipCtrl.DwarfWorkshopConditionalGroup = dwarfBayGroup;
            shipCtrl.Deck1Fov = fov1 > 10f ? fov1 : MotherShipInteriorGridData.Deck1VerticalFov;
            shipCtrl.Deck2Fov = fov2 > 10f ? fov2 : MotherShipInteriorGridData.Deck2VerticalFov;
            shipCtrl.Deck3Fov = fov3 > 10f ? fov3 : MotherShipInteriorGridData.Deck3VerticalFov;

            BindDeckFixedCamera(deck1Room, out shipCtrl.Deck1CameraPos, out shipCtrl.Deck1CameraTarget, out shipCtrl.Deck1HeroSpawn);
            BindDeckFixedCamera(deck2Room, out shipCtrl.Deck2CameraPos, out shipCtrl.Deck2CameraTarget, out shipCtrl.Deck2HeroSpawn);
            BindDeckFixedCamera(deck3Room, out shipCtrl.Deck3CameraPos, out shipCtrl.Deck3CameraTarget, out shipCtrl.Deck3HeroSpawn);

            if (shipCtrl.Deck2CameraPos != null && shipCtrl.Deck2CameraTarget != null)
            {
                cam.fieldOfView = shipCtrl.Deck2Fov;
                cam.transform.position = shipCtrl.Deck2CameraPos.position;
                cam.transform.LookAt(shipCtrl.Deck2CameraTarget.position, Vector3.up);
            }

            EnsureSceneInBuildSettings(ScenePath);
            AssetDatabase.SaveAssets();
            EditorSceneManager.SaveScene(scene, ScenePath);
            Debug.Log($"[MotherShipSceneBuilder] Cena AAA {ScenePath} salva com 3 salas 3D reais, 3 Câmeras Fixas (FOV V={shipCtrl.Deck1Fov:F1}/{shipCtrl.Deck2Fov:F1}/{shipCtrl.Deck3Fov:F1}), {sockets.Count} sockets e {placedReal3D} props encaixados!");
        }

        private static void BindDeckFixedCamera(GameObject roomRoot, out Transform camPos, out Transform camTarget, out Transform heroSpawn)
        {
            camPos = null;
            camTarget = null;
            heroSpawn = null;
            if (roomRoot == null) return;
            foreach (Transform t in roomRoot.GetComponentsInChildren<Transform>(true))
            {
                if (string.Equals(t.name, "Anchor_FixedCamera", StringComparison.OrdinalIgnoreCase)) camPos = t;
                else if (string.Equals(t.name, "Anchor_FixedCameraTarget", StringComparison.OrdinalIgnoreCase)) camTarget = t;
                else if (string.Equals(t.name, "Anchor_HeroSpawn", StringComparison.OrdinalIgnoreCase)) heroSpawn = t;
            }
        }

        private static GameObject InstantiateRealShipRoom(string resourcePath, string roomKey, Transform parent, Vector3 worldPos, out float verticalFov)
        {
            verticalFov = 0f;
            var prefab = Resources.Load<GameObject>(resourcePath);
            if (prefab == null)
            {
                Debug.LogWarning($"[MotherShipSceneBuilder] Sala 3D '{resourcePath}' não encontrada em Resources!");
                return null;
            }

            var inst = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
            if (inst == null) inst = UnityEngine.Object.Instantiate(prefab);
            inst.name = $"{roomKey}_Room3D";
            inst.transform.SetParent(parent, false);
            inst.transform.position = worldPos;
            inst.transform.rotation = Quaternion.identity;

            var matMap = LoadOrBuildRoomMaterialsFromManifest(roomKey, out verticalFov);
            foreach (var r in inst.GetComponentsInChildren<Renderer>(true))
            {
                var shared = r.sharedMaterials;
                bool anyChanged = false;
                for (int i = 0; i < shared.Length; i++)
                {
                    if (shared[i] == null) continue;
                    string cleanName = shared[i].name.Replace(" (Instance)", "").Trim();
                    int dot = cleanName.IndexOf('.');
                    string baseClean = dot > 0 ? cleanName.Substring(0, dot) : cleanName;
                    if ((matMap.TryGetValue(cleanName, out var urpMat) || matMap.TryGetValue(baseClean, out urpMat)) && urpMat != null)
                    {
                        shared[i] = urpMat;
                        anyChanged = true;
                    }
                }
                if (anyChanged) r.sharedMaterials = shared;
                r.shadowCastingMode = ShadowCastingMode.On;
                r.receiveShadows = true;
            }

            foreach (var mf in inst.GetComponentsInChildren<MeshFilter>(true))
            {
                if (mf.sharedMesh != null && mf.gameObject.GetComponent<Collider>() == null)
                    mf.gameObject.AddComponent<MeshCollider>().sharedMesh = mf.sharedMesh;
            }

            return inst;
        }

        private static Dictionary<string, Material> LoadOrBuildRoomMaterialsFromManifest(string roomKey, out float verticalFov)
        {
            verticalFov = 0f;
            var dict = new Dictionary<string, Material>(StringComparer.OrdinalIgnoreCase);
            string jsonPath = Path.Combine(Application.dataPath, "Resources", "Textures", "Ship", "Rooms", $"{roomKey}_materials.json");
            if (!File.Exists(jsonPath)) return dict;

            string raw = File.ReadAllText(jsonPath).Trim();
            RoomMaterialManifestDocument doc = raw.StartsWith("[", StringComparison.Ordinal)
                ? JsonUtility.FromJson<RoomMaterialManifestDocument>("{\"items\":" + raw + "}")
                : JsonUtility.FromJson<RoomMaterialManifestDocument>(raw);
            if (doc?.items == null) return dict;

            verticalFov = doc.camera_fov_vertical_deg_16_9;

            Shader urpLit = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            foreach (var e in doc.items)
            {
                string matKey = !string.IsNullOrEmpty(e.materialName) ? e.materialName : e.name;
                if (string.IsNullOrEmpty(matKey)) continue;

                string matPath = $"{RoomMaterialsDir}/{matKey}.mat";
                var existing = AssetDatabase.LoadAssetAtPath<Material>(matPath);
                var mat = existing != null ? existing : new Material(urpLit) { name = matKey };
                mat.shader = urpLit;
                mat.enableInstancing = true;

                float alpha = e.alpha > 0.0001f ? Mathf.Clamp01(e.alpha) : (e.baseColor != null && e.baseColor.Length >= 4 ? Mathf.Clamp01(e.baseColor[3]) : 1f);
                bool isTransparent = string.Equals(e.blendMode, "BLEND", StringComparison.OrdinalIgnoreCase) || alpha < 0.985f;

                Texture2D alb = LoadEditorResourceTex(e.albedo);
                Texture2D nrm = LoadEditorResourceTex(e.normal);
                Texture2D emi = LoadEditorResourceTex(e.emissive);
                Texture2D met = LoadEditorResourceTex(e.metallicMap);

                Color baseCol = (e.baseColor != null && e.baseColor.Length >= 3)
                    ? new Color(e.baseColor[0], e.baseColor[1], e.baseColor[2], alpha)
                    : new Color(0.8f, 0.8f, 0.8f, alpha);

                if (alb != null)
                {
                    if (mat.HasProperty("_BaseMap")) mat.SetTexture("_BaseMap", alb);
                    mat.mainTexture = alb;
                    if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", new Color(1f, 1f, 1f, alpha));
                }
                else
                {
                    if (mat.HasProperty("_BaseMap")) mat.SetTexture("_BaseMap", null);
                    if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", baseCol);
                    mat.color = baseCol;
                }

                if (nrm != null && mat.HasProperty("_BumpMap"))
                {
                    mat.EnableKeyword("_NORMALMAP");
                    mat.SetTexture("_BumpMap", nrm);
                }

                if (met != null && mat.HasProperty("_MetallicGlossMap"))
                {
                    mat.EnableKeyword("_METALLICSPECGLOSSMAP");
                    mat.SetTexture("_MetallicGlossMap", met);
                    if (mat.HasProperty("_Metallic")) mat.SetFloat("_Metallic", 1.0f);
                    if (mat.HasProperty("_Smoothness")) mat.SetFloat("_Smoothness", Mathf.Clamp01(e.smoothness > 0f ? e.smoothness : 0.65f));
                }
                else
                {
                    if (mat.HasProperty("_Metallic")) mat.SetFloat("_Metallic", Mathf.Clamp01(e.metallic));
                    if (mat.HasProperty("_Smoothness")) mat.SetFloat("_Smoothness", Mathf.Clamp01(e.smoothness));
                }

                if (isTransparent)
                {
                    if (mat.HasProperty("_Surface")) mat.SetFloat("_Surface", 1f);
                    if (mat.HasProperty("_Blend")) mat.SetFloat("_Blend", 0f);
                    if (mat.HasProperty("_SrcBlend")) mat.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
                    if (mat.HasProperty("_DstBlend")) mat.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
                    if (mat.HasProperty("_ZWrite")) mat.SetFloat("_ZWrite", 0f);
                    mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
                    mat.SetOverrideTag("RenderType", "Transparent");
                    mat.renderQueue = (int)RenderQueue.Transparent;
                }
                else
                {
                    if (mat.HasProperty("_Surface")) mat.SetFloat("_Surface", 0f);
                    if (mat.HasProperty("_SrcBlend")) mat.SetFloat("_SrcBlend", (float)BlendMode.One);
                    if (mat.HasProperty("_DstBlend")) mat.SetFloat("_DstBlend", (float)BlendMode.Zero);
                    if (mat.HasProperty("_ZWrite")) mat.SetFloat("_ZWrite", 1f);
                    mat.DisableKeyword("_SURFACE_TYPE_TRANSPARENT");
                    mat.SetOverrideTag("RenderType", "Opaque");
                    mat.renderQueue = -1;
                }

                if (emi != null && mat.HasProperty("_EmissionMap"))
                {
                    mat.EnableKeyword("_EMISSION");
                    mat.SetTexture("_EmissionMap", emi);
                    float emiScale = Mathf.Clamp(e.emissionStrength > 0.01f ? e.emissionStrength * 0.5f : 0.85f, 0.35f, 1.85f);
                    mat.SetColor("_EmissionColor", Color.white * emiScale);
                }
                else if (e.emissionStrength > 0.001f && e.emissionColor != null && e.emissionColor.Length >= 3 && mat.HasProperty("_EmissionColor"))
                {
                    mat.EnableKeyword("_EMISSION");
                    float emiScale = Mathf.Clamp(e.emissionStrength * 0.42f, 0.25f, 2.1f);
                    mat.SetColor("_EmissionColor", new Color(e.emissionColor[0], e.emissionColor[1], e.emissionColor[2]) * emiScale);
                }

                if (existing == null) AssetDatabase.CreateAsset(mat, matPath);
                else EditorUtility.SetDirty(mat);

                dict[matKey] = mat;
                if (!string.IsNullOrEmpty(e.name) && !dict.ContainsKey(e.name))
                    dict[e.name] = mat;
            }
            return dict;
        }

        private static Texture2D LoadEditorResourceTex(string resourceRelPath)
        {
            if (string.IsNullOrEmpty(resourceRelPath)) return null;
            string norm = resourceRelPath.Replace('\\', '/').TrimStart('/');
            string[] exts = { ".png", ".jpg", ".jpeg", ".tga" };
            for (int i = 0; i < exts.Length; i++)
            {
                string assetPath = $"Assets/Resources/{norm}{exts[i]}";
                var tex = AssetDatabase.LoadAssetAtPath<Texture2D>(assetPath);
                if (tex != null) return tex;
            }
            return Resources.Load<Texture2D>(norm);
        }

        private static Transform ResolveEmbeddedAnchorForSocket(GameObject deck1Room, GameObject deck2Room, GameObject deck3Room, string socketId)
        {
            GameObject targetRoom = null;
            string anchorName = null;

            switch (socketId)
            {
                // Deck 1 — Ponte de Comando
                case "Socket_L1_Elevator":    targetRoom = deck1Room; anchorName = "Anchor_Elevator"; break;
                case "Socket_L1_HeroSpawn":   targetRoom = deck1Room; anchorName = "Anchor_HeroSpawn"; break;
                case "Socket_L1_StarMapHolo": targetRoom = deck1Room; anchorName = "Anchor_StarMapHolo"; break;
                case "Socket_L1_PilotHelm":   targetRoom = deck1Room; anchorName = "Anchor_HelmConsole"; break;

                // Deck 2 — Sala de Máquinas & Oficina do Ferreiro
                case "Socket_L2_DwarfCounter3D":     targetRoom = deck2Room; anchorName = "Anchor_DwarfCounter"; break;
                case "Socket_L2_DwarfNpc3D":         targetRoom = deck2Room; anchorName = "Anchor_DwarfNpc"; break;
                case "Socket_L2_DwarfAnvil3D":       targetRoom = deck2Room; anchorName = "Anchor_DwarfAnvil"; break;
                case "Trigger_L2_DwarfShopAndForge": targetRoom = deck2Room; anchorName = "Anchor_DwarfTrigger"; break;
                case "Socket_L2_Elevator":           targetRoom = deck2Room; anchorName = "Anchor_Elevator"; break;
                case "Socket_L2_HeroSpawn":          targetRoom = deck2Room; anchorName = "Anchor_HeroSpawn"; break;
                case "Socket_L2_ReactorCore":        targetRoom = deck2Room; anchorName = "Anchor_ReactorCore"; break;
                case "Socket_L2_ShipCheckpoint":     return null; // usa coordenada calibrada em MotherShipInteriorGridData (Z=9.20, visível acima da HUD)

                // Deck 3 — Dormitórios & Cozinha
                case "Socket_L3_Elevator":          targetRoom = deck3Room; anchorName = "Anchor_Elevator"; break;
                case "Socket_L3_HeroSpawn":         targetRoom = deck3Room; anchorName = "Anchor_HeroSpawn"; break;
                case "Socket_L3_KitchenCounter":    targetRoom = deck3Room; anchorName = "Anchor_KitchenCounter"; break;
                case "Socket_L3_BanterDiningTable": targetRoom = deck3Room; anchorName = "Anchor_DiningTable"; break;
                case "Socket_L3_CaptainCabin":      targetRoom = deck3Room; anchorName = "Anchor_Cabins"; break;
            }

            if (targetRoom == null || string.IsNullOrEmpty(anchorName)) return null;

            foreach (Transform t in targetRoom.GetComponentsInChildren<Transform>(true))
            {
                if (string.Equals(t.name, anchorName, StringComparison.OrdinalIgnoreCase))
                    return t;
            }
            return null;
        }

        private static float ResolvePropTargetHeight(string socketId)
        {
            switch (socketId)
            {
                case "Socket_L2_DwarfCounter3D": return 0.98f;
                case "Socket_L2_DwarfNpc3D":     return 1.38f;
                case "Socket_L2_DwarfAnvil3D":   return 0.92f;
                case "Socket_L2_ShipCheckpoint": return PlanetDiscover.Presentation.ShipAlive.MotherShipAliveFx.CheckpointUprightHeight;
                default: return 0f;
            }
        }

        private static void ScaleAndGroundToLocalZero(GameObject go, float targetHeight)
        {
            var renderers = go.GetComponentsInChildren<Renderer>(true);
            if (renderers.Length == 0) return;

            Bounds b = renderers[0].bounds;
            for (int i = 1; i < renderers.Length; i++) b.Encapsulate(renderers[i].bounds);
            if (b.size.y > 0.005f)
                go.transform.localScale *= (targetHeight / b.size.y);

            b = renderers[0].bounds;
            for (int i = 1; i < renderers.Length; i++) b.Encapsulate(renderers[i].bounds);
            float groundY = go.transform.parent != null ? go.transform.parent.position.y : 0f;
            go.transform.position += new Vector3(0f, groundY - b.min.y, 0f);
        }

        private static void ConfigureRoomNormalMaps()
        {
            string shipDir = Path.Combine(Application.dataPath, "Resources", "Textures", "Ship");
            if (!Directory.Exists(shipDir)) return;
            foreach (string file in Directory.GetFiles(shipDir, "*_normal.png", SearchOption.AllDirectories))
            {
                string rel = "Assets" + file.Substring(Application.dataPath.Length).Replace('\\', '/');
                var imp = AssetImporter.GetAtPath(rel) as TextureImporter;
                if (imp != null && imp.textureType != TextureImporterType.NormalMap)
                {
                    imp.textureType = TextureImporterType.NormalMap;
                    imp.SaveAndReimport();
                }
            }
        }

        private static void ConfigureFerreiro2DTexturesAlpha()
        {
            string[] alphaIcons =
            {
                "Assets/Resources/Textures/UI/panels/icon_anvil_hammer_forge.png",
                "Assets/Resources/Textures/UI/panels/icon_tab_buyback.png",
                "Assets/Resources/Textures/UI/panels/icon_tab_dismantle.png",
                "Assets/Resources/Textures/UI/panels/icon_resource_metal.png",
                "Assets/Resources/Textures/UI/panels/icon_resource_mineral.png",
                "Assets/Resources/Textures/UI/panels/icon_rune_socket_slot.png"
            };
            foreach (string path in alphaIcons)
            {
                var imp = AssetImporter.GetAtPath(path) as TextureImporter;
                if (imp == null) continue;
                bool changed = false;
                if (!imp.alphaIsTransparency) { imp.alphaIsTransparency = true; changed = true; }
                if (imp.mipmapEnabled) { imp.mipmapEnabled = false; changed = true; }
                if (imp.crunchedCompression) { imp.crunchedCompression = false; changed = true; }
                if (changed) imp.SaveAndReimport();
            }
        }

        private static void EnsureSceneInBuildSettings(string scenePath)
        {
            var list = new List<EditorBuildSettingsScene>(EditorBuildSettings.scenes);
            int idx = list.FindIndex(s => string.Equals(s.path, scenePath, StringComparison.OrdinalIgnoreCase));
            if (idx < 0)
            {
                list.Add(new EditorBuildSettingsScene(scenePath, true));
                EditorBuildSettings.scenes = list.ToArray();
            }
            else if (!list[idx].enabled)
            {
                list[idx].enabled = true;
                EditorBuildSettings.scenes = list.ToArray();
            }
        }

        private static Material GetOrCreateUrpMat(string name, Color baseCol, float metallic, float smoothness, Color? emission = null)
        {
            string assetPath = $"{MaterialsDir}/{name}.mat";
            var existing = AssetDatabase.LoadAssetAtPath<Material>(assetPath);
            var shader = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            var mat = existing != null ? existing : new Material(shader);
            mat.color = baseCol;
            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", baseCol);
            if (mat.HasProperty("_Metallic")) mat.SetFloat("_Metallic", metallic);
            if (mat.HasProperty("_Smoothness")) mat.SetFloat("_Smoothness", smoothness);
            if (emission.HasValue && mat.HasProperty("_EmissionColor"))
            {
                mat.EnableKeyword("_EMISSION");
                mat.SetColor("_EmissionColor", emission.Value);
            }
            if (existing == null) AssetDatabase.CreateAsset(mat, assetPath);
            else EditorUtility.SetDirty(mat);
            return mat;
        }

        private static Material GetOrCreateShipPropPbrMat(string matName, string texBaseResourcePath)
        {
            string assetPath = $"{MaterialsDir}/{matName}.mat";
            var existing = AssetDatabase.LoadAssetAtPath<Material>(assetPath);
            var shader = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            var mat = existing != null ? existing : new Material(shader);

            var albedo = Resources.Load<Texture2D>($"{texBaseResourcePath}_albedo");
            var normal = Resources.Load<Texture2D>($"{texBaseResourcePath}_normal");
            var metallic = Resources.Load<Texture2D>($"{texBaseResourcePath}_metallic");
            var emissive = Resources.Load<Texture2D>($"{texBaseResourcePath}_emissive");

            if (albedo != null)
            {
                if (mat.HasProperty("_BaseMap")) mat.SetTexture("_BaseMap", albedo);
                mat.mainTexture = albedo;
                if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", Color.white);
            }
            if (normal != null && mat.HasProperty("_BumpMap"))
            {
                mat.EnableKeyword("_NORMALMAP");
                mat.SetTexture("_BumpMap", normal);
            }
            if (metallic != null && mat.HasProperty("_MetallicGlossMap"))
            {
                mat.EnableKeyword("_METALLICSPECGLOSSMAP");
                mat.SetTexture("_MetallicGlossMap", metallic);
            }
            if (emissive != null && mat.HasProperty("_EmissionMap"))
            {
                mat.EnableKeyword("_EMISSION");
                mat.SetTexture("_EmissionMap", emissive);
                mat.SetColor("_EmissionColor", Color.white * 0.92f);
            }

            if (existing == null) AssetDatabase.CreateAsset(mat, assetPath);
            else EditorUtility.SetDirty(mat);
            return mat;
        }

        private static void ApplyMaterialToAllRenderers(GameObject root, Material mat)
        {
            if (root == null || mat == null) return;
            foreach (var r in root.GetComponentsInChildren<Renderer>(true))
                r.sharedMaterial = mat;
        }

        private static GameObject CreateBox(string name, Transform parent, Vector3 pos, Vector3 scale, Material mat)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.position = pos;
            go.transform.localScale = scale;
            if (mat != null) go.GetComponent<Renderer>().sharedMaterial = mat;
            return go;
        }

        private static void AddPointLight(string name, Transform parent, Vector3 pos, Color col, float intensity, float range)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.position = pos;
            var l = go.AddComponent<Light>();
            l.type = LightType.Point;
            l.color = col;
            l.intensity = intensity;
            l.range = range;
        }
    }
}
