using System;
using System.Collections.Generic;
using PlanetDiscover.Core.Items;
using UnityEngine;
using UnityEngine.Rendering;

namespace PlanetDiscover.Presentation.UI
{
    /// <summary>
    /// Fábrica procedural de modelos 3D Mock (URP Lit PBR) para TODOS os itens que ainda não possuem
    /// arquivo <c>.fbx/.glb/.prefab</c> próprio em <c>Resources/Models/</c>, além do construtor de
    /// pilhas 3D dinâmicas de moedas <c>SOB</c> (usando a moeda 3D real em <c>Resources/Models/Currency/sob_coin</c>
    /// assim que enviada, ou a moeda 3D mock dourada enquanto não chegar).
    ///
    /// Compartilhada 1:1 pelo Visualizador 3D de Hover/Vitrine (<see cref="Item3DInspectionStage"/>)
    /// e pelos Drops 3D no chão (<c>WorldLootDrop3D</c>). Todos os renderers saem com malha e material
    /// URP válidos (100% compatível com <c>InteractableVisualGuard</c>).
    /// </summary>
    public static class Item3DMockFactory
    {
        private static readonly Dictionary<string, Material> MaterialCache =
            new Dictionary<string, Material>(StringComparer.Ordinal);

        private static GameObject _cachedRealSobCoinPrefab;
        private static string _cachedRealSobCoinPath;
        private static bool _sobCoinLookupDone;

        public static void ClearCaches()
        {
            _sobCoinLookupDone = false;
            _cachedRealSobCoinPrefab = null;
            _cachedRealSobCoinPath = null;
        }

        public static bool TryLoadRealSobCoinPrefab(out GameObject prefab, out string resolvedPath)
        {
            if (!_sobCoinLookupDone)
            {
                _sobCoinLookupDone = true;
                _cachedRealSobCoinPrefab = null;
                _cachedRealSobCoinPath = null;
                var paths = WorldLootDropRules.SobCoinResourcePaths;
                for (int i = 0; i < paths.Length; i++)
                {
                    var loaded = Resources.Load<GameObject>(paths[i]);
                    if (loaded != null)
                    {
                        _cachedRealSobCoinPrefab = loaded;
                        _cachedRealSobCoinPath = paths[i];
                        break;
                    }
                }
            }
            prefab = _cachedRealSobCoinPrefab;
            resolvedPath = _cachedRealSobCoinPath ?? string.Empty;
            return prefab != null;
        }

        /// <summary>
        /// Cria um GameObject 3D mock reconhecível para o item informado, sem colisores sólidos e com materiais PBR válidos.
        /// </summary>
        public static GameObject CreateItemMock(ItemDefinition def, string fallbackItemId, Transform parent = null)
        {
            string id = def != null && !string.IsNullOrWhiteSpace(def.Id)
                ? def.Id
                : (string.IsNullOrWhiteSpace(fallbackItemId) ? "item_mock" : fallbackItemId.Trim());

            Item3DMockShape shape = Item3DMockCatalog.ResolveMockShape(def, id);
            Item3DMockPalette pal = Item3DMockCatalog.ResolvePalette(def, shape, id);

            var root = new GameObject($"Item3DMock_{id}");
            if (parent != null)
                root.transform.SetParent(parent, false);

            Material matMain = GetSharedMaterial(pal.PrimaryRgb, pal.Metallic, pal.Smoothness, 0u, 0f);
            Material matTrim = GetSharedMaterial(pal.TrimRgb, Mathf.Min(0.95f, pal.Metallic + 0.18f), Mathf.Min(0.95f, pal.Smoothness + 0.10f), 0u, 0f);
            Material matGlow = GetSharedMaterial(pal.EmissiveRgb, 0.15f, 0.90f, pal.EmissiveRgb, 1.35f);
            Material matDark = GetSharedMaterial(0x1E2530, 0.45f, 0.50f, 0u, 0f);

            switch (shape)
            {
                case Item3DMockShape.PotionFlask:
                    BuildPotionFlask(root.transform, matMain, matTrim, matGlow, matDark);
                    break;
                case Item3DMockShape.ArmorChest:
                    BuildArmorChest(root.transform, matMain, matTrim, matGlow, matDark);
                    break;
                case Item3DMockShape.ArmorHelmet:
                    BuildArmorHelmet(root.transform, matMain, matTrim, matGlow, matDark);
                    break;
                case Item3DMockShape.ArmorGloves:
                    BuildArmorGloves(root.transform, matMain, matTrim, matGlow, matDark);
                    break;
                case Item3DMockShape.ArmorLegs:
                    BuildArmorLegs(root.transform, matMain, matTrim, matGlow, matDark);
                    break;
                case Item3DMockShape.ArmorBoots:
                    BuildArmorBoots(root.transform, matMain, matTrim, matGlow, matDark);
                    break;
                case Item3DMockShape.JewelryRing:
                    BuildJewelryRing(root.transform, matMain, matTrim, matGlow);
                    break;
                case Item3DMockShape.JewelryNecklace:
                    BuildJewelryNecklace(root.transform, matMain, matTrim, matGlow);
                    break;
                case Item3DMockShape.Shield:
                    BuildShield(root.transform, matMain, matTrim, matGlow, matDark);
                    break;
                case Item3DMockShape.WeaponBlade:
                    BuildWeaponBlade(root.transform, matMain, matTrim, matGlow, matDark);
                    break;
                case Item3DMockShape.WeaponHeavy:
                    BuildWeaponHeavy(root.transform, matMain, matTrim, matGlow, matDark);
                    break;
                case Item3DMockShape.WeaponRanged:
                    BuildWeaponRanged(root.transform, matMain, matTrim, matGlow, matDark);
                    break;
                case Item3DMockShape.WeaponArcane:
                    BuildWeaponArcane(root.transform, matMain, matTrim, matGlow, matDark);
                    break;
                case Item3DMockShape.GemCrystal:
                    BuildGemCrystal(root.transform, matMain, matTrim, matGlow);
                    break;
                case Item3DMockShape.OreIngot:
                    BuildOreIngot(root.transform, matMain, matTrim, matGlow);
                    break;
                case Item3DMockShape.FoodDish:
                    BuildFoodDish(root.transform, matMain, matTrim, matGlow, matDark);
                    break;
                case Item3DMockShape.SeedPouch:
                    BuildSeedPouch(root.transform, matMain, matTrim, matGlow);
                    break;
                case Item3DMockShape.ShipModule:
                    BuildShipModule(root.transform, matMain, matTrim, matGlow, matDark);
                    break;
                case Item3DMockShape.Backpack:
                    BuildBackpack(root.transform, matMain, matTrim, matGlow, matDark);
                    break;
                case Item3DMockShape.PetCompanion:
                    BuildPetCompanion(root.transform, matMain, matTrim, matGlow, matDark);
                    break;
                case Item3DMockShape.MonsterTrophy:
                    BuildMonsterTrophy(root.transform, matMain, matTrim, matGlow, matDark);
                    break;
                default:
                    BuildGenericCrate(root.transform, matMain, matTrim, matGlow, matDark);
                    break;
            }

            return root;
        }

        /// <summary>
        /// Constrói uma pilha 3D dinâmica de moedas SOB seguindo <see cref="SobCoinPilePlan"/>.
        /// Sobrecarga simplificada compatível com chamadores sem animação por camadas.
        /// </summary>
        public static GameObject BuildSobCoinPileVisual(SobCoinPilePlan plan, Transform parent, out bool usedRealCoinAsset)
        {
            return BuildSobCoinPileVisual(plan, parent, out usedRealCoinAsset, out _, out _);
        }

        /// <summary>
        /// Constrói uma pilha/morro 3D real de moedas SOB seguindo <see cref="SobCoinPilePlan"/>.
        /// - Usa automaticamente a moeda 3D real (<c>Resources/Models/Currency/sob_coin</c>) com PBR 1K completo
        ///   (Albedo + Normal + Metallic/Smoothness + Emissive ciano) via <c>EquipmentPbrMaterialBinder</c>.
        /// - Agrupa moedas por camada de empilhamento (<see cref="SobCoinTransform.StackLayer"/>) combinando a malha
        ///   em 1..6 draw calls totais mesmo para montanhas de 280 moedas reais (zero peso em GPU!).
        /// - Retorna os transforms das ondas (<paramref name="waveTransforms"/>) para queda/empilhamento progressivo
        ///   e as malhas geradas em runtime (<paramref name="ownedRuntimeMeshes"/>) para descarte limpo em <c>OnDestroy</c>.
        /// </summary>
        public static GameObject BuildSobCoinPileVisual(
            SobCoinPilePlan plan,
            Transform parent,
            out bool usedRealCoinAsset,
            out List<Transform> waveTransforms,
            out List<Mesh> ownedRuntimeMeshes)
        {
            usedRealCoinAsset = false;
            waveTransforms = new List<Transform>(WorldLootDropRules.MaxStackingWaves);
            ownedRuntimeMeshes = new List<Mesh>(WorldLootDropRules.MaxStackingWaves);

            var root = new GameObject($"SobCoinPile3D_{plan?.SobAmount ?? 0}");
            if (parent != null)
                root.transform.SetParent(parent, false);

            if (plan == null || plan.Coins == null || plan.Coins.Length == 0)
            {
                // Segurança: garante ao menos 1 moeda visível para satisfazer InteractableVisualGuard
                var fallbackWave = new GameObject("SobCoinWave_0");
                fallbackWave.transform.SetParent(root.transform, false);
                waveTransforms.Add(fallbackWave.transform);
                CreateSingleMockSobCoin(fallbackWave.transform, new Vector3(0f, WorldLootDropRules.StandardCoinThicknessMeters * 0.5f, 0f), Quaternion.identity, 1f);
                return root;
            }

            GameObject realPrefab;
            string realPath;
            bool hasReal = TryLoadRealSobCoinPrefab(out realPrefab, out realPath);
            usedRealCoinAsset = hasReal;

            float realNormScale = 1f;
            Vector3 realCenterOffset = Vector3.zero;
            Quaternion realBaseRot = Quaternion.identity;
            string realAssetKey = Item3DModelResolver.ExtractAssetKey(realPath);
            Mesh combineSourceMesh = null;
            Matrix4x4 combineSourceLocalMtx = Matrix4x4.identity;
            Material realSharedMat = null;

            if (hasReal)
            {
                realSharedMat = PlanetDiscover.Presentation.Characters.EquipmentPbrMaterialBinder
                    .TryGetSharedPbrMaterial(realPath, emissionIntensity: 1.65f);

                // Mede 1 amostra para normalizar exatamente para StandardCoinDiameterMeters (0,058 m)
                var sample = UnityEngine.Object.Instantiate(realPrefab);
                sample.transform.position = Vector3.zero;
                sample.transform.rotation = Quaternion.identity;
                sample.transform.localScale = Vector3.one;
                StripPhysicsComponents(sample);
                realBaseRot = realPrefab.transform.localRotation;

                if (TryComputeRendererBounds(sample, out Bounds b))
                {
                    float maxHorizontal = Mathf.Max(b.size.x, b.size.z);
                    if (maxHorizontal < 0.0001f) maxHorizontal = Mathf.Max(b.size.x, Mathf.Max(b.size.y, b.size.z));
                    if (maxHorizontal > 0.0001f)
                        realNormScale = WorldLootDropRules.StandardCoinDiameterMeters / maxHorizontal;
                    realCenterOffset = -b.center * realNormScale;
                }

                // Detecta malha legível única para combinar todas as moedas de cada onda em 1 único draw call!
                var mfs = sample.GetComponentsInChildren<MeshFilter>(true);
                if (mfs != null && mfs.Length == 1 && mfs[0] != null && mfs[0].sharedMesh != null
                    && mfs[0].sharedMesh.isReadable && mfs[0].sharedMesh.subMeshCount == 1)
                {
                    combineSourceMesh = mfs[0].sharedMesh;
                    Matrix4x4 meshToSample = sample.transform.worldToLocalMatrix * mfs[0].transform.localToWorldMatrix;
                    Matrix4x4 normMtx = Matrix4x4.TRS(realCenterOffset, Quaternion.identity, Vector3.one * realNormScale);
                    combineSourceLocalMtx = normMtx * meshToSample;

                    if (realSharedMat == null)
                    {
                        var sampleMr = mfs[0].GetComponent<MeshRenderer>();
                        if (sampleMr != null && sampleMr.sharedMaterial != null)
                            realSharedMat = sampleMr.sharedMaterial;
                    }
                }

                if (Application.isPlaying) UnityEngine.Object.Destroy(sample);
                else UnityEngine.Object.DestroyImmediate(sample);
            }

            int waveCount = Mathf.Clamp(plan.AnimationWaveCount > 0 ? plan.AnimationWaveCount : 1, 1, WorldLootDropRules.MaxStackingWaves);
            var waveBuckets = new List<SobCoinTransform>[waveCount];
            for (int w = 0; w < waveCount; w++)
                waveBuckets[w] = new List<SobCoinTransform>(Mathf.Max(4, plan.Coins.Length / waveCount + 2));

            for (int i = 0; i < plan.Coins.Length; i++)
            {
                var c = plan.Coins[i];
                int wIdx = Mathf.Clamp(c.StackLayer, 0, waveCount - 1);
                waveBuckets[wIdx].Add(c);
            }

            bool canCombineReal = hasReal && combineSourceMesh != null && realSharedMat != null;

            for (int w = 0; w < waveCount; w++)
            {
                var bucket = waveBuckets[w];
                if (bucket.Count == 0) continue;

                var waveGo = new GameObject("SobCoinWave_" + w);
                waveGo.transform.SetParent(root.transform, false);
                waveGo.transform.localPosition = Vector3.zero;
                waveGo.transform.localRotation = Quaternion.identity;
                waveGo.transform.localScale = Vector3.one;
                waveTransforms.Add(waveGo.transform);

                if (canCombineReal)
                {
                    var combineInstances = new CombineInstance[bucket.Count];
                    int totalVerts = 0;
                    int srcVertCount = combineSourceMesh.vertexCount;

                    for (int i = 0; i < bucket.Count; i++)
                    {
                        var c = bucket[i];
                        Matrix4x4 coinMtx = Matrix4x4.TRS(
                            new Vector3(c.X, c.Y, c.Z),
                            Quaternion.Euler(c.PitchDeg, c.YawDeg, c.RollDeg),
                            Vector3.one * c.Scale);
                        combineInstances[i] = new CombineInstance
                        {
                            mesh = combineSourceMesh,
                            subMeshIndex = 0,
                            transform = coinMtx * combineSourceLocalMtx
                        };
                        totalVerts += srcVertCount;
                    }

                    var combinedMesh = new Mesh
                    {
                        name = $"SobPileMesh_{plan.SobAmount}_W{w}",
                        hideFlags = HideFlags.DontSave
                    };
                    if (totalVerts > 60000)
                        combinedMesh.indexFormat = IndexFormat.UInt32;
                    combinedMesh.CombineMeshes(combineInstances, mergeSubMeshes: true, useMatrices: true);
                    combinedMesh.RecalculateBounds();
                    ownedRuntimeMeshes.Add(combinedMesh);

                    var mf = waveGo.AddComponent<MeshFilter>();
                    mf.sharedMesh = combinedMesh;
                    var mr = waveGo.AddComponent<MeshRenderer>();
                    mr.sharedMaterial = realSharedMat;
                    mr.shadowCastingMode = ShadowCastingMode.On;
                    mr.receiveShadows = true;
                }
                else
                {
                    for (int i = 0; i < bucket.Count; i++)
                    {
                        var c = bucket[i];
                        var slot = new GameObject($"SobCoin_{w}_{i}");
                        slot.transform.SetParent(waveGo.transform, false);
                        slot.transform.localPosition = new Vector3(c.X, c.Y, c.Z);
                        slot.transform.localRotation = Quaternion.Euler(c.PitchDeg, c.YawDeg, c.RollDeg);
                        slot.transform.localScale = Vector3.one * c.Scale;

                        if (hasReal)
                        {
                            var inst = UnityEngine.Object.Instantiate(realPrefab, slot.transform);
                            inst.name = "SobCoinMesh";
                            inst.transform.localPosition = realCenterOffset;
                            inst.transform.localRotation = realBaseRot;
                            inst.transform.localScale = Vector3.one * realNormScale;
                            StripPhysicsComponents(inst);
                            bool boundPbr = PlanetDiscover.Presentation.Characters.EquipmentPbrMaterialBinder
                                .ApplyExternalPbrOrPreserveNative(inst, realPath, disableShadows: false, emissionIntensity: 1.65f);
                            if (!boundPbr)
                                AAAVisualMaterialUpgrader.UpgradeInstantiatedModel(inst, realAssetKey);
                        }
                        else
                        {
                            CreateSingleMockSobCoin(slot.transform, Vector3.zero, Quaternion.identity, 1f);
                        }
                    }
                }
            }

            return root;
        }

        /// <summary>Cria uma única moeda SOB 3D mock (disco dourado chanfrado + aro elevado + núcleo estrelar emissivo).</summary>
        public static GameObject CreateSingleMockSobCoin(Transform parent, Vector3 localPos, Quaternion localRot, float scale)
        {
            var coin = new GameObject("MockSobCoin");
            if (parent != null) coin.transform.SetParent(parent, false);
            coin.transform.localPosition = localPos;
            coin.transform.localRotation = localRot;
            coin.transform.localScale = Vector3.one * scale;

            Material matGold = GetSharedMaterial(0xF5BE38, 0.90f, 0.84f, 0x7A4B00, 0.25f);
            Material matRim = GetSharedMaterial(0xFFE68A, 0.94f, 0.90f, 0xB87E14, 0.35f);
            Material matCore = GetSharedMaterial(0xFFF6C2, 0.50f, 0.92f, 0xFFCF48, 1.30f);

            float d = WorldLootDropRules.StandardCoinDiameterMeters;
            float t = WorldLootDropRules.StandardCoinThicknessMeters;

            // Corpo principal da moeda
            AddPart(coin.transform, PrimitiveType.Cylinder, "CoinDisc",
                Vector3.zero, Vector3.zero, new Vector3(d, t * 0.5f, d), matGold);
            // Aro metálico ligeiramente mais largo/brilhante
            AddPart(coin.transform, PrimitiveType.Cylinder, "CoinRim",
                Vector3.zero, Vector3.zero, new Vector3(d * 1.04f, t * 0.30f, d * 1.04f), matRim);
            // Emblema estelar em relevo nas duas faces
            AddPart(coin.transform, PrimitiveType.Cube, "CoinStarA",
                Vector3.zero, new Vector3(0f, 45f, 0f), new Vector3(d * 0.44f, t * 1.12f, d * 0.44f), matCore);
            AddPart(coin.transform, PrimitiveType.Cube, "CoinStarB",
                Vector3.zero, Vector3.zero, new Vector3(d * 0.44f, t * 1.12f, d * 0.44f), matCore);

            return coin;
        }

        // =====================================================================
        // CONSTRUTORES DE SILHUETAS 3D MOCK POR CATEGORIA / SLOT
        // =====================================================================

        private static void BuildPotionFlask(Transform r, Material main, Material trim, Material glow, Material dark)
        {
            // Base esférica com líquido brilhante + anel metálico + pescoço + rolha
            AddPart(r, PrimitiveType.Sphere, "FlaskBody", new Vector3(0f, 0.24f, 0f), Vector3.zero, new Vector3(0.46f, 0.44f, 0.46f), main);
            AddPart(r, PrimitiveType.Sphere, "FlaskLiquidGlow", new Vector3(0f, 0.22f, 0f), Vector3.zero, new Vector3(0.36f, 0.32f, 0.36f), glow);
            AddPart(r, PrimitiveType.Cylinder, "FlaskCollar", new Vector3(0f, 0.47f, 0f), Vector3.zero, new Vector3(0.22f, 0.04f, 0.22f), trim);
            AddPart(r, PrimitiveType.Cylinder, "FlaskNeck", new Vector3(0f, 0.56f, 0f), Vector3.zero, new Vector3(0.14f, 0.10f, 0.14f), main);
            AddPart(r, PrimitiveType.Cylinder, "FlaskCork", new Vector3(0f, 0.68f, 0f), Vector3.zero, new Vector3(0.12f, 0.06f, 0.12f), dark);
        }

        private static void BuildArmorChest(Transform r, Material main, Material trim, Material glow, Material dark)
        {
            AddPart(r, PrimitiveType.Cube, "CuirassCore", new Vector3(0f, 0.42f, 0f), Vector3.zero, new Vector3(0.56f, 0.64f, 0.34f), main);
            AddPart(r, PrimitiveType.Cube, "ChestPlate", new Vector3(0f, 0.48f, 0.14f), new Vector3(-8f, 0f, 0f), new Vector3(0.48f, 0.34f, 0.12f), trim);
            AddPart(r, PrimitiveType.Sphere, "PauldronL", new Vector3(-0.36f, 0.64f, 0f), new Vector3(0f, 0f, 18f), new Vector3(0.30f, 0.24f, 0.32f), trim);
            AddPart(r, PrimitiveType.Sphere, "PauldronR", new Vector3(0.36f, 0.64f, 0f), new Vector3(0f, 0f, -18f), new Vector3(0.30f, 0.24f, 0.32f), trim);
            AddPart(r, PrimitiveType.Cube, "Belt", new Vector3(0f, 0.12f, 0f), Vector3.zero, new Vector3(0.52f, 0.10f, 0.36f), dark);
            AddPart(r, PrimitiveType.Sphere, "ReactorCore", new Vector3(0f, 0.50f, 0.21f), Vector3.zero, new Vector3(0.14f, 0.14f, 0.08f), glow);
        }

        private static void BuildArmorHelmet(Transform r, Material main, Material trim, Material glow, Material dark)
        {
            AddPart(r, PrimitiveType.Sphere, "HelmDome", new Vector3(0f, 0.34f, 0f), Vector3.zero, new Vector3(0.50f, 0.52f, 0.52f), main);
            AddPart(r, PrimitiveType.Cube, "HelmCrest", new Vector3(0f, 0.56f, -0.02f), new Vector3(-10f, 0f, 0f), new Vector3(0.08f, 0.22f, 0.46f), trim);
            AddPart(r, PrimitiveType.Cube, "HelmVisor", new Vector3(0f, 0.33f, 0.22f), Vector3.zero, new Vector3(0.34f, 0.10f, 0.10f), glow);
            AddPart(r, PrimitiveType.Cylinder, "HelmCollar", new Vector3(0f, 0.12f, 0f), Vector3.zero, new Vector3(0.42f, 0.06f, 0.42f), dark);
        }

        private static void BuildArmorGloves(Transform r, Material main, Material trim, Material glow, Material dark)
        {
            for (int side = -1; side <= 1; side += 2)
            {
                float sx = side * 0.20f;
                AddPart(r, PrimitiveType.Cube, "GauntletCuff" + side, new Vector3(sx, 0.18f, 0f), new Vector3(8f, 0f, side * -6f), new Vector3(0.22f, 0.34f, 0.24f), main);
                AddPart(r, PrimitiveType.Cube, "GauntletFist" + side, new Vector3(sx, 0.38f, 0.04f), Vector3.zero, new Vector3(0.20f, 0.18f, 0.22f), trim);
                AddPart(r, PrimitiveType.Cube, "GauntletGem" + side, new Vector3(sx, 0.30f, 0.13f), Vector3.zero, new Vector3(0.08f, 0.08f, 0.04f), glow);
                AddPart(r, PrimitiveType.Cube, "GauntletTrim" + side, new Vector3(sx, 0.04f, 0f), Vector3.zero, new Vector3(0.24f, 0.05f, 0.26f), dark);
            }
        }

        private static void BuildArmorLegs(Transform r, Material main, Material trim, Material glow, Material dark)
        {
            AddPart(r, PrimitiveType.Cube, "WaistBand", new Vector3(0f, 0.56f, 0f), Vector3.zero, new Vector3(0.54f, 0.14f, 0.30f), dark);
            AddPart(r, PrimitiveType.Cube, "BeltBuckle", new Vector3(0f, 0.56f, 0.16f), Vector3.zero, new Vector3(0.14f, 0.10f, 0.05f), glow);
            for (int side = -1; side <= 1; side += 2)
            {
                float sx = side * 0.16f;
                AddPart(r, PrimitiveType.Cylinder, "LegPlate" + side, new Vector3(sx, 0.28f, 0f), Vector3.zero, new Vector3(0.22f, 0.28f, 0.24f), main);
                AddPart(r, PrimitiveType.Sphere, "KneeGuard" + side, new Vector3(sx, 0.28f, 0.12f), Vector3.zero, new Vector3(0.16f, 0.14f, 0.10f), trim);
            }
        }

        private static void BuildArmorBoots(Transform r, Material main, Material trim, Material glow, Material dark)
        {
            for (int side = -1; side <= 1; side += 2)
            {
                float sx = side * 0.19f;
                AddPart(r, PrimitiveType.Cylinder, "BootShaft" + side, new Vector3(sx, 0.26f, -0.04f), Vector3.zero, new Vector3(0.20f, 0.22f, 0.20f), main);
                AddPart(r, PrimitiveType.Cube, "BootFoot" + side, new Vector3(sx, 0.09f, 0.08f), Vector3.zero, new Vector3(0.20f, 0.14f, 0.36f), trim);
                AddPart(r, PrimitiveType.Cube, "BootSole" + side, new Vector3(sx, 0.02f, 0.08f), Vector3.zero, new Vector3(0.22f, 0.04f, 0.38f), dark);
                AddPart(r, PrimitiveType.Cube, "BootGem" + side, new Vector3(sx, 0.32f, 0.07f), Vector3.zero, new Vector3(0.07f, 0.09f, 0.04f), glow);
            }
        }

        private static void BuildJewelryRing(Transform r, Material main, Material trim, Material glow)
        {
            const int segs = 12;
            const float ringR = 0.24f;
            for (int i = 0; i < segs; i++)
            {
                float a = i * (360f / segs) * Mathf.Deg2Rad;
                Vector3 p = new Vector3(Mathf.Cos(a) * ringR, 0.28f + Mathf.Sin(a) * ringR, 0f);
                AddPart(r, PrimitiveType.Cube, "Band_" + i, p, new Vector3(0f, 0f, i * (360f / segs)), new Vector3(0.07f, 0.15f, 0.10f), trim);
            }
            AddPart(r, PrimitiveType.Cube, "CrownSetting", new Vector3(0f, 0.56f, 0f), new Vector3(0f, 45f, 0f), new Vector3(0.18f, 0.12f, 0.18f), main);
            AddPart(r, PrimitiveType.Sphere, "RingGem", new Vector3(0f, 0.64f, 0f), Vector3.zero, new Vector3(0.18f, 0.18f, 0.18f), glow);
        }

        private static void BuildJewelryNecklace(Transform r, Material main, Material trim, Material glow)
        {
            const int segs = 10;
            for (int i = 0; i < segs; i++)
            {
                float t = (float)i / (segs - 1);
                float a = Mathf.Lerp(-125f, 125f, t) * Mathf.Deg2Rad;
                Vector3 p = new Vector3(Mathf.Sin(a) * 0.28f, 0.42f + Mathf.Cos(a) * 0.24f, 0f);
                AddPart(r, PrimitiveType.Sphere, "Chain_" + i, p, Vector3.zero, new Vector3(0.06f, 0.06f, 0.06f), trim);
            }
            AddPart(r, PrimitiveType.Cylinder, "Medallion", new Vector3(0f, 0.18f, 0f), new Vector3(90f, 0f, 0f), new Vector3(0.28f, 0.04f, 0.28f), main);
            AddPart(r, PrimitiveType.Cube, "PendantGem", new Vector3(0f, 0.18f, 0.05f), new Vector3(0f, 0f, 45f), new Vector3(0.16f, 0.16f, 0.08f), glow);
        }

        private static void BuildShield(Transform r, Material main, Material trim, Material glow, Material dark)
        {
            AddPart(r, PrimitiveType.Cube, "ShieldPlate", new Vector3(0f, 0.42f, 0f), Vector3.zero, new Vector3(0.58f, 0.72f, 0.10f), main);
            AddPart(r, PrimitiveType.Cube, "ShieldRimTop", new Vector3(0f, 0.76f, 0.02f), Vector3.zero, new Vector3(0.62f, 0.07f, 0.13f), trim);
            AddPart(r, PrimitiveType.Cube, "ShieldRimBot", new Vector3(0f, 0.08f, 0.02f), new Vector3(0f, 0f, 45f), new Vector3(0.24f, 0.24f, 0.11f), trim);
            AddPart(r, PrimitiveType.Sphere, "ShieldBoss", new Vector3(0f, 0.44f, 0.07f), Vector3.zero, new Vector3(0.20f, 0.20f, 0.10f), glow);
            AddPart(r, PrimitiveType.Cube, "ShieldGrip", new Vector3(0f, 0.42f, -0.09f), Vector3.zero, new Vector3(0.10f, 0.26f, 0.08f), dark);
        }

        private static void BuildWeaponBlade(Transform r, Material main, Material trim, Material glow, Material dark)
        {
            AddPart(r, PrimitiveType.Cylinder, "Grip", new Vector3(0f, 0.14f, 0f), Vector3.zero, new Vector3(0.06f, 0.14f, 0.06f), dark);
            AddPart(r, PrimitiveType.Sphere, "Pommel", new Vector3(0f, 0.02f, 0f), Vector3.zero, new Vector3(0.10f, 0.10f, 0.10f), trim);
            AddPart(r, PrimitiveType.Cube, "Crossguard", new Vector3(0f, 0.29f, 0f), Vector3.zero, new Vector3(0.34f, 0.06f, 0.09f), trim);
            AddPart(r, PrimitiveType.Cube, "Blade", new Vector3(0f, 0.68f, 0f), Vector3.zero, new Vector3(0.11f, 0.74f, 0.035f), main);
            AddPart(r, PrimitiveType.Cube, "BladeEnergy", new Vector3(0f, 0.68f, 0f), Vector3.zero, new Vector3(0.04f, 0.68f, 0.045f), glow);
        }

        private static void BuildWeaponHeavy(Transform r, Material main, Material trim, Material glow, Material dark)
        {
            AddPart(r, PrimitiveType.Cylinder, "Shaft", new Vector3(0f, 0.46f, 0f), Vector3.zero, new Vector3(0.065f, 0.46f, 0.065f), dark);
            AddPart(r, PrimitiveType.Cube, "AxeHeadL", new Vector3(-0.20f, 0.76f, 0f), new Vector3(0f, 0f, 12f), new Vector3(0.32f, 0.34f, 0.06f), main);
            AddPart(r, PrimitiveType.Cube, "AxeHeadR", new Vector3(0.20f, 0.76f, 0f), new Vector3(0f, 0f, -12f), new Vector3(0.32f, 0.34f, 0.06f), main);
            AddPart(r, PrimitiveType.Cube, "AxeCollar", new Vector3(0f, 0.76f, 0f), Vector3.zero, new Vector3(0.16f, 0.20f, 0.14f), trim);
            AddPart(r, PrimitiveType.Sphere, "AxeCore", new Vector3(0f, 0.76f, 0.08f), Vector3.zero, new Vector3(0.10f, 0.10f, 0.08f), glow);
        }

        private static void BuildWeaponRanged(Transform r, Material main, Material trim, Material glow, Material dark)
        {
            AddPart(r, PrimitiveType.Cube, "Stock", new Vector3(-0.26f, 0.24f, 0f), new Vector3(0f, 0f, -8f), new Vector3(0.34f, 0.14f, 0.09f), dark);
            AddPart(r, PrimitiveType.Cube, "Receiver", new Vector3(0.02f, 0.28f, 0f), Vector3.zero, new Vector3(0.34f, 0.16f, 0.11f), main);
            AddPart(r, PrimitiveType.Cylinder, "Barrel", new Vector3(0.34f, 0.30f, 0f), new Vector3(0f, 0f, 90f), new Vector3(0.07f, 0.26f, 0.07f), trim);
            AddPart(r, PrimitiveType.Cube, "EnergyRail", new Vector3(0.18f, 0.37f, 0f), Vector3.zero, new Vector3(0.42f, 0.045f, 0.06f), glow);
        }

        private static void BuildWeaponArcane(Transform r, Material main, Material trim, Material glow, Material dark)
        {
            AddPart(r, PrimitiveType.Cylinder, "StaffShaft", new Vector3(0f, 0.42f, 0f), Vector3.zero, new Vector3(0.055f, 0.42f, 0.055f), dark);
            AddPart(r, PrimitiveType.Cube, "CrownL", new Vector3(-0.14f, 0.86f, 0f), new Vector3(0f, 0f, 24f), new Vector3(0.06f, 0.24f, 0.06f), trim);
            AddPart(r, PrimitiveType.Cube, "CrownR", new Vector3(0.14f, 0.86f, 0f), new Vector3(0f, 0f, -24f), new Vector3(0.06f, 0.24f, 0.06f), trim);
            AddPart(r, PrimitiveType.Sphere, "ArcaneOrb", new Vector3(0f, 0.90f, 0f), Vector3.zero, new Vector3(0.20f, 0.20f, 0.20f), glow);
            AddPart(r, PrimitiveType.Cylinder, "Ring", new Vector3(0f, 0.72f, 0f), Vector3.zero, new Vector3(0.14f, 0.04f, 0.14f), main);
        }

        private static void BuildGemCrystal(Transform r, Material main, Material trim, Material glow)
        {
            AddPart(r, PrimitiveType.Cube, "CrystalCore", new Vector3(0f, 0.36f, 0f), new Vector3(0f, 45f, 0f), new Vector3(0.28f, 0.56f, 0.28f), main);
            AddPart(r, PrimitiveType.Cube, "CrystalTipTop", new Vector3(0f, 0.64f, 0f), new Vector3(45f, 45f, 0f), new Vector3(0.20f, 0.20f, 0.20f), glow);
            AddPart(r, PrimitiveType.Cube, "CrystalShardL", new Vector3(-0.18f, 0.22f, 0.04f), new Vector3(12f, 20f, 26f), new Vector3(0.14f, 0.34f, 0.14f), glow);
            AddPart(r, PrimitiveType.Cube, "CrystalShardR", new Vector3(0.17f, 0.20f, -0.05f), new Vector3(-10f, -30f, -22f), new Vector3(0.13f, 0.30f, 0.13f), trim);
        }

        private static void BuildOreIngot(Transform r, Material main, Material trim, Material glow)
        {
            AddPart(r, PrimitiveType.Cube, "IngotBase", new Vector3(0f, 0.12f, 0f), new Vector3(0f, 15f, 0f), new Vector3(0.56f, 0.20f, 0.28f), main);
            AddPart(r, PrimitiveType.Cube, "IngotTop", new Vector3(0f, 0.24f, 0f), new Vector3(0f, 15f, 0f), new Vector3(0.44f, 0.08f, 0.20f), trim);
            AddPart(r, PrimitiveType.Cube, "IngotVein", new Vector3(0.06f, 0.26f, 0f), new Vector3(0f, 15f, 0f), new Vector3(0.16f, 0.05f, 0.14f), glow);
        }

        private static void BuildFoodDish(Transform r, Material main, Material trim, Material glow, Material dark)
        {
            AddPart(r, PrimitiveType.Cylinder, "Plate", new Vector3(0f, 0.04f, 0f), Vector3.zero, new Vector3(0.58f, 0.03f, 0.58f), trim);
            AddPart(r, PrimitiveType.Sphere, "MealMound", new Vector3(0f, 0.14f, 0f), Vector3.zero, new Vector3(0.40f, 0.22f, 0.40f), main);
            AddPart(r, PrimitiveType.Sphere, "GarnishA", new Vector3(0.10f, 0.24f, 0.06f), Vector3.zero, new Vector3(0.11f, 0.08f, 0.11f), glow);
            AddPart(r, PrimitiveType.Sphere, "GarnishB", new Vector3(-0.08f, 0.22f, -0.05f), Vector3.zero, new Vector3(0.10f, 0.08f, 0.10f), dark);
        }

        private static void BuildSeedPouch(Transform r, Material main, Material trim, Material glow)
        {
            AddPart(r, PrimitiveType.Sphere, "PouchBody", new Vector3(0f, 0.22f, 0f), Vector3.zero, new Vector3(0.42f, 0.36f, 0.42f), main);
            AddPart(r, PrimitiveType.Cylinder, "PouchTie", new Vector3(0f, 0.40f, 0f), Vector3.zero, new Vector3(0.18f, 0.04f, 0.18f), trim);
            AddPart(r, PrimitiveType.Cube, "SproutLeafL", new Vector3(-0.08f, 0.50f, 0f), new Vector3(0f, 0f, 28f), new Vector3(0.14f, 0.05f, 0.09f), glow);
            AddPart(r, PrimitiveType.Cube, "SproutLeafR", new Vector3(0.08f, 0.52f, 0f), new Vector3(0f, 0f, -24f), new Vector3(0.14f, 0.05f, 0.09f), glow);
        }

        private static void BuildShipModule(Transform r, Material main, Material trim, Material glow, Material dark)
        {
            AddPart(r, PrimitiveType.Cylinder, "ModuleChassis", new Vector3(0f, 0.28f, 0f), Vector3.zero, new Vector3(0.54f, 0.22f, 0.54f), dark);
            AddPart(r, PrimitiveType.Cube, "ModuleFinA", new Vector3(0f, 0.28f, 0f), Vector3.zero, new Vector3(0.68f, 0.14f, 0.18f), main);
            AddPart(r, PrimitiveType.Cube, "ModuleFinB", new Vector3(0f, 0.28f, 0f), new Vector3(0f, 90f, 0f), new Vector3(0.68f, 0.14f, 0.18f), trim);
            AddPart(r, PrimitiveType.Sphere, "WarpCore", new Vector3(0f, 0.34f, 0f), Vector3.zero, new Vector3(0.24f, 0.24f, 0.24f), glow);
        }

        private static void BuildBackpack(Transform r, Material main, Material trim, Material glow, Material dark)
        {
            AddPart(r, PrimitiveType.Cube, "PackBody", new Vector3(0f, 0.32f, 0f), Vector3.zero, new Vector3(0.46f, 0.54f, 0.28f), main);
            AddPart(r, PrimitiveType.Cube, "PackPocket", new Vector3(0f, 0.22f, 0.16f), Vector3.zero, new Vector3(0.32f, 0.22f, 0.10f), trim);
            AddPart(r, PrimitiveType.Cube, "PackStrapL", new Vector3(-0.14f, 0.32f, -0.15f), Vector3.zero, new Vector3(0.08f, 0.48f, 0.05f), dark);
            AddPart(r, PrimitiveType.Cube, "PackStrapR", new Vector3(0.14f, 0.32f, -0.15f), Vector3.zero, new Vector3(0.08f, 0.48f, 0.05f), dark);
            AddPart(r, PrimitiveType.Cube, "PackMedCross", new Vector3(0f, 0.22f, 0.22f), Vector3.zero, new Vector3(0.12f, 0.04f, 0.03f), glow);
        }

        private static void BuildPetCompanion(Transform r, Material main, Material trim, Material glow, Material dark)
        {
            AddPart(r, PrimitiveType.Sphere, "PetBody", new Vector3(0f, 0.26f, 0f), Vector3.zero, new Vector3(0.44f, 0.38f, 0.48f), main);
            AddPart(r, PrimitiveType.Sphere, "PetHead", new Vector3(0f, 0.48f, 0.18f), Vector3.zero, new Vector3(0.30f, 0.28f, 0.30f), trim);
            AddPart(r, PrimitiveType.Sphere, "PetEyeL", new Vector3(-0.07f, 0.51f, 0.31f), Vector3.zero, new Vector3(0.06f, 0.06f, 0.05f), glow);
            AddPart(r, PrimitiveType.Sphere, "PetEyeR", new Vector3(0.07f, 0.51f, 0.31f), Vector3.zero, new Vector3(0.06f, 0.06f, 0.05f), glow);
            AddPart(r, PrimitiveType.Cube, "PetCollar", new Vector3(0f, 0.38f, 0.14f), Vector3.zero, new Vector3(0.24f, 0.06f, 0.24f), dark);
        }

        private static void BuildMonsterTrophy(Transform r, Material main, Material trim, Material glow, Material dark)
        {
            AddPart(r, PrimitiveType.Sphere, "RelicCore", new Vector3(0f, 0.28f, 0f), Vector3.zero, new Vector3(0.36f, 0.36f, 0.36f), main);
            AddPart(r, PrimitiveType.Cube, "ClawA", new Vector3(-0.18f, 0.36f, 0f), new Vector3(0f, 0f, 28f), new Vector3(0.08f, 0.38f, 0.08f), trim);
            AddPart(r, PrimitiveType.Cube, "ClawB", new Vector3(0.18f, 0.36f, 0f), new Vector3(0f, 0f, -28f), new Vector3(0.08f, 0.38f, 0.08f), trim);
            AddPart(r, PrimitiveType.Sphere, "EssenceGlow", new Vector3(0f, 0.30f, 0.12f), Vector3.zero, new Vector3(0.16f, 0.16f, 0.16f), glow);
            AddPart(r, PrimitiveType.Cylinder, "BasePedestal", new Vector3(0f, 0.05f, 0f), Vector3.zero, new Vector3(0.34f, 0.05f, 0.34f), dark);
        }

        private static void BuildGenericCrate(Transform r, Material main, Material trim, Material glow, Material dark)
        {
            AddPart(r, PrimitiveType.Cube, "CrateBody", new Vector3(0f, 0.26f, 0f), Vector3.zero, new Vector3(0.48f, 0.44f, 0.48f), main);
            AddPart(r, PrimitiveType.Cube, "CrateBands", new Vector3(0f, 0.26f, 0f), Vector3.zero, new Vector3(0.52f, 0.10f, 0.52f), trim);
            AddPart(r, PrimitiveType.Cube, "CrateLid", new Vector3(0f, 0.50f, 0f), Vector3.zero, new Vector3(0.50f, 0.06f, 0.50f), dark);
            AddPart(r, PrimitiveType.Cube, "CrateSeal", new Vector3(0f, 0.26f, 0.26f), new Vector3(0f, 0f, 45f), new Vector3(0.12f, 0.12f, 0.04f), glow);
        }

        // =====================================================================
        // HELPERS DE MALHA E MATERIAIS PBR COMPARTILHADOS (ZERO LEAK)
        // =====================================================================

        private static GameObject AddPart(
            Transform parent,
            PrimitiveType primitive,
            string name,
            Vector3 localPos,
            Vector3 localEuler,
            Vector3 localScale,
            Material mat)
        {
            var go = GameObject.CreatePrimitive(primitive);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localRotation = Quaternion.Euler(localEuler);
            go.transform.localScale = localScale;

            var col = go.GetComponent<Collider>();
            if (col != null)
            {
                if (Application.isPlaying) UnityEngine.Object.Destroy(col);
                else UnityEngine.Object.DestroyImmediate(col);
            }

            var mr = go.GetComponent<MeshRenderer>();
            if (mr != null)
            {
                mr.sharedMaterial = mat;
                mr.shadowCastingMode = ShadowCastingMode.On;
                mr.receiveShadows = true;
            }
            return go;
        }

        private static Material GetSharedMaterial(uint rgb, float metallic, float smoothness, uint emissiveRgb, float emissiveIntensity)
        {
            string key = $"{rgb:X6}_{Mathf.RoundToInt(metallic * 100)}_{Mathf.RoundToInt(smoothness * 100)}_{emissiveRgb:X6}_{Mathf.RoundToInt(emissiveIntensity * 100)}";
            if (MaterialCache.TryGetValue(key, out var cached) && cached != null && cached.shader != null)
                return cached;

            Shader sh = Shader.Find("Universal Render Pipeline/Lit")
                ?? Shader.Find("Standard")
                ?? Shader.Find("Universal Render Pipeline/Simple Lit")
                ?? Shader.Find("Sprites/Default");

            var mat = new Material(sh)
            {
                name = "PD_Item3DMock_" + key,
                hideFlags = HideFlags.HideAndDontSave
            };

            Color baseColor = HexToColor(rgb);
            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", baseColor);
            if (mat.HasProperty("_Color")) mat.SetColor("_Color", baseColor);
            if (mat.HasProperty("_Metallic")) mat.SetFloat("_Metallic", Mathf.Clamp01(metallic));
            if (mat.HasProperty("_Smoothness")) mat.SetFloat("_Smoothness", Mathf.Clamp01(smoothness));
            if (mat.HasProperty("_Glossiness")) mat.SetFloat("_Glossiness", Mathf.Clamp01(smoothness));

            if (emissiveIntensity > 0.01f && emissiveRgb != 0u && mat.HasProperty("_EmissionColor"))
            {
                mat.EnableKeyword("_EMISSION");
                mat.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
                mat.SetColor("_EmissionColor", HexToColor(emissiveRgb) * emissiveIntensity);
            }

            MaterialCache[key] = mat;
            return mat;
        }

        private static Color HexToColor(uint rgb)
        {
            float r = ((rgb >> 16) & 0xFF) / 255f;
            float g = ((rgb >> 8) & 0xFF) / 255f;
            float b = (rgb & 0xFF) / 255f;
            return new Color(r, g, b, 1f);
        }

        public static void StripPhysicsComponents(GameObject go)
        {
            if (go == null) return;
            foreach (var col in go.GetComponentsInChildren<Collider>(true))
            {
                if (Application.isPlaying) UnityEngine.Object.Destroy(col);
                else UnityEngine.Object.DestroyImmediate(col);
            }
            foreach (var rb in go.GetComponentsInChildren<Rigidbody>(true))
            {
                if (Application.isPlaying) UnityEngine.Object.Destroy(rb);
                else UnityEngine.Object.DestroyImmediate(rb);
            }
        }

        public static bool TryComputeRendererBounds(GameObject go, out Bounds bounds)
        {
            bounds = default;
            if (go == null) return false;
            var renderers = go.GetComponentsInChildren<Renderer>(true);
            bool has = false;
            for (int i = 0; i < renderers.Length; i++)
            {
                var r = renderers[i];
                if (r == null || r is ParticleSystemRenderer || r is TrailRenderer) continue;
                if (!has) { bounds = r.bounds; has = true; }
                else bounds.Encapsulate(r.bounds);
            }
            return has;
        }
    }
}
