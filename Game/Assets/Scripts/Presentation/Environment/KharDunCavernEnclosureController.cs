using System;
using System.Collections.Generic;
using PlanetDiscover.Core.Story;
using PlanetDiscover.Presentation.Environment;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace PlanetDiscover.Presentation
{
    /// <summary>
    /// Enclausuramento subterrâneo AAA para as cavernas de Khar-Dûn (Cenário B — Caverna dos 4 Pilares
    /// e Cenário C — Cidade do Koor, Galerias 5× &amp; Cidadela Final do Colosso):
    /// 1) Ergue paredões rochosos esculpidos em 3 estratos (19,5–28,5 m) com textura seamless tileable
    ///    (<c>khardun_cavern_wall_strata_{albedo,normal,emissive}</c>) + tangentes reais (<c>RecalculateTangents</c>)
    ///    e iluminação mineral legível — eliminando completamente paredes pretas chapadas sem detalhe;
    /// 2) Divide as paredes altas em chunks espaciais (~6,4 m) ligados ao <see cref="KharDunEdgeOccluderFader"/>
    ///    na layer IgnoreRaycast (2), de modo que apenas o paredão entre câmera e herói fique translúcido;
    /// 3) Posiciona formações rochosas de obsidiana com veios cristalinos (<c>cavern_obsidian_cliff_a</c>)
    ///    ao longo dos paredões e cantos estratégicos;
    /// 4) Gera poças realistas e visíveis de água subterrânea (<see cref="RealisticWaterSurfaceLibrary"/>)
    ///    espalhadas pelo chão da caverna (7 no Cenário B, 18 ao longo da caverna 5× do Cenário C) com borda
    ///    de pedra úmida, reflexos cintilantes, gotas caindo do teto e ondas reativas aos passos do herói;
    /// 5) Integra o <see cref="CavernAtmosphereVfxController"/> (feixes diagonais multi-raios de luz volumétrica,
    ///    névoas esmeralda/violeta/magma rasteiras, braseiros quentes com halo no piso e vaga-lumes dourados) +
    ///    grading 3-tons (sombras índigo-violeta × névoa esmeralda × tochas âmbar) e Bloom HDR calibrado.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class KharDunCavernEnclosureController : MonoBehaviour
    {
        public const string RootName = "KharDun_CavernEnclosure_HighWalls";
        public const string PhysicalCollidersRootName = "Enclosure_PhysicalColliders";
        public const string ObsidianCliffResourcePath = "Models/KharDun/cavern_obsidian_cliff_a";
        public const string WallStrataAlbedoResource = "Textures/KharDun/khardun_cavern_wall_strata_albedo";
        public const string WallStrataNormalResource = "Textures/KharDun/khardun_cavern_wall_strata_normal";
        public const string WallStrataEmissiveResource = "Textures/KharDun/khardun_cavern_wall_strata_emissive";

        public const float InteriorWallMinHeightMeters = 19.5f;
        public const float InteriorWallMaxHeightMeters = 24.5f;
        public const float PerimeterWallHeightMeters = 28.5f;
        public const float OuterHorizonRingHeightMeters = 46.0f;
        public const int ChunkSizeCells = 4;
        /// <summary>Escala uniforme (xz) das formacoes de rocha; altura = xz x ate <see cref="CliffMaxVerticalStretch"/>.</summary>
        public const float CliffUniformScaleMin = 3.4f;
        public const float CliffUniformScaleMax = 5.6f;
        public const float CliffMaxVerticalStretch = 1.22f;
        /// <summary>Repeticoes da textura de estratos sobre o UV 0-1 da malha (mesma densidade dos paredoes: ~0,22/m).</summary>
        public const float CliffTextureTiling = 2.2f;

        public int BuiltWallChunkCount { get; private set; }
        public int SpawnedObsidianCliffCount { get; private set; }
        public int SpawnedCavernWaterPoolCount { get; private set; }
        public float MaxBuiltWallTopY { get; private set; }
        public bool HasOuterHorizonRing { get; private set; }
        public CavernAtmosphereVfxController AtmosphereVfx { get; private set; }
        public KharDunCenarioBRealisticDresser CenarioBDresser { get; private set; }

        private struct CavernWaterPoolBounds
        {
            public Vector3 Center;
            public float RadiusX;
            public float RadiusZ;
        }

        private KharDunSceneRuntimeController _runtime;
        private Material _cavernWaterMat;
        private Material _salaoWaterMat;
        private readonly WaterSurfaceRippleTracker _cavernWaterRipples = new WaterSurfaceRippleTracker();
        private readonly List<CavernWaterPoolBounds> _waterPools = new List<CavernWaterPoolBounds>(20);

        public static KharDunCavernEnclosureController EnsureInScene(KharDunSceneRuntimeController runtime)
        {
            if (runtime == null) return null;
            if (runtime.SceneKind != KharDunSceneKind.CenarioB_CavernaDos4Pilares
                && runtime.SceneKind != KharDunSceneKind.CenarioC_CidadeDoKoorEColosso)
                return null;

            var existing = FindFirstObjectByType<KharDunCavernEnclosureController>();
            if (existing != null) return existing;

            var go = new GameObject(RootName);
            var ctrl = go.AddComponent<KharDunCavernEnclosureController>();
            ctrl.BuildForScene(runtime);
            return ctrl;
        }

        public void BuildForScene(KharDunSceneRuntimeController runtime)
        {
            if (runtime == null) return;
            _runtime = runtime;
            bool isCenarioB = runtime.SceneKind == KharDunSceneKind.CenarioB_CavernaDos4Pilares;

            int width, height;
            float tileSize, originX, originZ;
            bool[,] isWall;
            bool[,] isWalkable;
            KharDunCenarioBGridData gridB = null;
            KharDunCenarioCGridData gridC = null;

            if (isCenarioB)
            {
                gridB = runtime.GridB ?? KharDunCenarioBGridData.Build();
                width = KharDunCenarioBGridData.Width;
                height = KharDunCenarioBGridData.Height;
                tileSize = KharDunCenarioBGridData.TileSizeMeters;
                originX = 0f;
                originZ = 0f;
                isWall = new bool[width, height];
                isWalkable = new bool[width, height];
                for (int x = 0; x < width; x++)
                for (int y = 0; y < height; y++)
                {
                    isWall[x, y] = gridB.Kinds[x, y] == KharDunCenarioBTileKind.CavernWall;
                    isWalkable[x, y] = gridB.WalkableBase[x, y] || gridB.Kinds[x, y] == KharDunCenarioBTileKind.CrystalBridge;
                }
            }
            else
            {
                gridC = runtime.GridC ?? KharDunCenarioCGridData.Build();
                width = KharDunCenarioCGridData.Width;
                height = KharDunCenarioCGridData.Height;
                tileSize = KharDunCenarioCGridData.TileSizeMeters;
                originX = KharDunCenarioCGridData.WorldOriginX;
                originZ = KharDunCenarioCGridData.WorldOriginZ;
                isWall = new bool[width, height];
                isWalkable = new bool[width, height];
                for (int x = 0; x < width; x++)
                for (int y = 0; y < height; y++)
                {
                    isWall[x, y] = gridC.Kinds[x, y] == KharDunCenarioCTileKind.CavernRock;
                    isWalkable[x, y] = gridC.Walkable[x, y];
                }
            }

            Material wallMat = CreateCavernCliffMaterial(isCenarioB);
            Material darkVoidMat = CreateAbyssVoidMaterial(isCenarioB);
            var faderRenderers = new List<Renderer>(512);

            BuiltWallChunkCount = 0;
            SpawnedObsidianCliffCount = 0;
            MaxBuiltWallTopY = 0f;

            int obstacleLayer = SolidWorldPropColliders.ObstacleLayerIndex;
            Transform physCollidersRoot = ResetOrCreatePhysicalCollidersRoot(obstacleLayer);

            // 1. Paredões esculpidos em 3 estratos (19,5–28,5 m) com textura seamless + normal + tangentes
            BuildChunkedCavernCliffs(width, height, tileSize, originX, originZ, isWall, isWalkable, wallMat, faderRenderers, physCollidersRoot, obstacleLayer);

            // 2. Formações de obsidiana com veios cristalinos (cavern_obsidian_cliff_a) ao longo das paredes expostas
            SpawnObsidianCliffAccents(width, height, tileSize, originX, originZ, isWall, isWalkable, isCenarioB, gridB, gridC, faderRenderers, physCollidersRoot, obstacleLayer);

            Physics.SyncTransforms();

            // 3. Anel perimetral monumental UV-tiled de 46 m + abismo escuro cobrindo 100% do mapa (incl. Cidadela Final a oeste)
            ComputeAbyssBounds(width, height, tileSize, originX, originZ, isCenarioB, out Vector3 abyssCenter, out Vector3 abyssSize);
            BuildOuterCavernHorizonEnclosure(width, height, tileSize, originX, originZ, wallMat, darkVoidMat, abyssCenter, abyssSize);
            DarkenLegacyHorizonSkirt(darkVoidMat, abyssCenter, abyssSize, isCenarioB);
            ApplyClosedCavernFogAndCamera(runtime, isCenarioB);

            // 3b. No Cenário B, reconstrói o piso contínuo esculpido (0.8m) + bordas chanfradas + dressing Drive AAA antes das poças
            if (isCenarioB)
                CenarioBDresser = KharDunCenarioBRealisticDresser.EnsureBuilt(this, gridB, null);

            // 4. Poças de água subterrânea realistas e cintilantes no chão da caverna (+ gotas do teto + wakes)
            BuildCavernWaterPools(runtime, isCenarioB, gridB, gridC);

            // 5. Luzes volumétricas diagonais, mantos de névoa esmeralda/violeta/magma, braseiros quentes e vaga-lumes AAA
            var poolCenters = new List<Vector3>(_waterPools.Count);
            for (int i = 0; i < _waterPools.Count; i++)
                poolCenters.Add(_waterPools[i].Center);
            var boundsMin = new Vector3(originX, 0f, originZ);
            var boundsMax = new Vector3(originX + width * tileSize, 0f, originZ + height * tileSize);
            Func<Vector3, bool> isWalkableGround = worldPos =>
            {
                int gx = Mathf.FloorToInt((worldPos.x - originX) / tileSize);
                int gy = (height - 1) - Mathf.FloorToInt((worldPos.z - originZ) / tileSize);
                if (gx < 0 || gy < 0 || gx >= width || gy >= height) return false;
                if (isCenarioB && gridB != null)
                    return gridB.WalkableBase[gx, gy];
                if (!isCenarioB && gridC != null)
                    return gridC.Walkable[gx, gy];
                return isWalkable[gx, gy];
            };
            AtmosphereVfx = CavernAtmosphereVfxController.EnsureForKharDunCavern(
                transform, isCenarioB, poolCenters, boundsMin, boundsMax, isWalkableGround);

            // 5b. Desliga apenas os MeshRenderers das paredes legadas quebradas (no Cenário C também inclui Edge_* e EnvF1_ChaoForaDoGrid)
            HideBrokenCenarioBLegacyWallRenderers(isCenarioB, transform);

            // 5c. ReflectionProbes box-projected para reflexos reais na água e basalto úmido (Águas, Abismo, Cidadela do Boss)
            BuildCavernReflectionProbes(gridC, isCenarioB);

            // 6. Registra chunks e rochas altas ativos no KharDunEdgeOccluderFader (layer 2 IgnoreRaycast) para nunca tampar o herói
            RegisterWithOccluderFader(faderRenderers, isCenarioB);
        }

        private void BuildCavernWaterPools(
            KharDunSceneRuntimeController runtime,
            bool isCenarioB,
            KharDunCenarioBGridData gridB,
            KharDunCenarioCGridData gridC)
        {
            var cam = runtime != null ? (runtime.TacticalCamera ?? Camera.main) : Camera.main;
            RealisticWaterSurfaceLibrary.EnsureCameraWaterFeatures(cam);

            var poolsRoot = new GameObject("KharDunCavern_WaterPools").transform;
            poolsRoot.SetParent(transform, false);

            _cavernWaterMat = RealisticWaterSurfaceLibrary.CreateWaterMaterial(
                RealisticWaterPreset.CavernDampEmerald,
                isCenarioB ? "KD_CenarioB_CavernWater" : "KD_CenarioC_CavernWater",
                useUvEdgeFallback: true);
            var wetUnderlayMat = RealisticWaterSurfaceLibrary.CreateCavernWetStoneUnderlayMaterial(
                isCenarioB ? "KD_CenarioB_WetRockRim" : "KD_CenarioC_WetRockRim");

            _waterPools.Clear();
            SpawnedCavernWaterPoolCount = 0;

            const int ox = KharDunCenarioCGridData.LegacyOffsetX;
            const int oy = KharDunCenarioCGridData.LegacyOffsetY;

            // (gx, gy, radiusX, radiusZ, yawDeg, addShimmerLight) em tiles 100% verificados sobre piso plano andável (incluindo margem 1,12x para borda úmida)
            var specs = isCenarioB
                ? new (float gx, float gy, float rx, float rz, float yaw, bool shimmer)[]
                {
                    (20.5f,  5.3f, 4.6f, 2.3f,   8f, true),  // Anel Norte úmido (fora de CavernWall)
                    (20.5f, 25.7f, 4.6f, 2.3f,  -8f, true),  // Anel Sul úmido (fora de CavernWall)
                    (32.4f, 11.0f, 2.6f, 2.1f,  15f, false), // Alcova Leste-Norte (fora de CavernWall)
                    (32.4f, 20.0f, 2.6f, 2.1f, -15f, false), // Alcova Leste-Sul (fora de CavernWall)
                    (24.0f, 15.5f, 4.4f, 3.8f,   8f, true),  // Margem leste da Ilha Central
                    ( 8.5f, 10.5f, 2.3f, 1.8f, -15f, false), // Bacia Noroeste (sobre piso andável, fora do abismo)
                    ( 8.5f, 20.5f, 2.3f, 1.8f,  15f, false), // Bacia Sudoeste (sobre piso andável, fora do abismo)
                }
                : new (float gx, float gy, float rx, float rz, float yaw, bool shimmer)[]
                {
                    // Setor 1 (Leste — Cidade de Koor, entrada e antigo Salão dos Ecos)
                    (ox + 46.0f, oy + 17.5f, 4.0f, 4.4f,  18f, false), // Bifurcação úmida da entrada
                    (ox + 30.0f, oy + 32.5f, 4.4f, 5.6f, -16f, true),  // Margem Oeste da Cidade de Koor
                    (ox +  6.0f, oy +  8.5f, 4.8f, 5.2f,  10f, true),  // Bacia Norte do Salão dos Ecos
                    (ox +  6.0f, oy + 34.0f, 4.8f, 5.4f, -12f, false), // Bacia Sul do Salão dos Ecos
                    // Setor 2 (Galerias das Águas Subterrâneas — centro-leste 5×)
                    ( 93.0f, 30.0f, 5.2f, 4.2f,  14f, true),           // Bacia NO do Salão Central das Águas
                    (107.5f, 42.0f, 4.4f, 3.0f,   0f, true),           // Bacia SE do Salão Central das Águas (elev=0 uniforme)
                    ( 93.5f, 15.0f, 5.4f, 4.8f,   8f, true),           // Lago raso central da Ala Norte Alagada (elev=0 uniforme)
                    ( 83.0f, 20.0f, 4.2f, 3.4f, -22f, false),          // Poça oeste da Ala Norte
                    ( 94.0f, 57.5f, 4.5f, 5.2f,   0f, true),           // Espelho d'água da Ala Sul Submersa (elev=0 uniforme)
                    (109.0f, 56.0f, 4.0f, 3.6f,  20f, false),          // Poça leste da Ala Sul
                    // Setor 3 (Abismo dos Cristais — centro-oeste 5×)
                    ( 51.0f, 30.0f, 3.5f, 2.0f,   0f, true),           // Poça cristalina NO da Câmara dos Cristais (elev=0 uniforme)
                    ( 63.0f, 41.0f, 4.2f, 3.2f, -15f, false),          // Poça cristalina SE da Câmara dos Cristais (elev=0 uniforme)
                    ( 50.0f, 16.5f, 6.2f, 5.6f,   6f, true),           // Espelho cristalino da Galeria Norte
                    ( 41.5f, 57.0f, 6.2f, 5.0f,   0f, true),           // Grande Lago Subterrâneo Sul (elev=0 uniforme)
                    ( 62.0f, 56.5f, 4.2f, 3.8f,  24f, false),          // Poça de entrada do Lago Sul
                    ( 31.0f, 36.0f, 4.2f, 3.4f,  -8f, false),          // Espelho úmido na Avenida do Colosso
                    // Setor 4 (Cidadela Final do Boss no extremo Oeste!)
                    (  9.0f, 22.0f, 5.8f, 4.6f,  10f, true),           // Bacia tática alagada Norte da Cidadela Final
                    (  9.0f, 50.0f, 5.8f, 4.6f, -12f, true),           // Bacia tática alagada Sul da Cidadela Final
                };

            for (int i = 0; i < specs.Length; i++)
            {
                var sp = specs[i];
                int ix = Mathf.RoundToInt(sp.gx);
                int iy = Mathf.RoundToInt(sp.gy);
                if (isCenarioB)
                {
                    if (ix < 0 || iy < 0 || ix >= KharDunCenarioBGridData.Width || iy >= KharDunCenarioBGridData.Height) continue;
                    if (gridB != null && !gridB.WalkableBase[ix, iy]) continue;
                }
                else
                {
                    if (ix < 0 || iy < 0 || ix >= KharDunCenarioCGridData.Width || iy >= KharDunCenarioCGridData.Height) continue;
                    if (gridC != null && !gridC.Walkable[ix, iy]) continue;
                    // A bacia NO do Salão Central vira lâmina d'água contínua (abaixo): a poça elíptica antiga sai.
                    if (ix == 93 && iy == 30) continue;
                }

                float wx = isCenarioB ? KharDunCenarioBGridData.GridToWorldX(sp.gx) : KharDunCenarioCGridData.GridToWorldX(sp.gx);
                float wz = isCenarioB ? KharDunCenarioBGridData.GridToWorldZ(sp.gy) : KharDunCenarioCGridData.GridToWorldZ(sp.gy);
                float baseY = isCenarioB
                    ? (gridB != null ? gridB.GetWorldYAt(ix, iy) : 0.45f)
                    : (gridC != null ? gridC.GetWorldYAt(ix, iy) : 0.45f);

                // Amostra a altura exata do piso 3D físico para colar a água ~4,2 cm acima sem z-fighting nem afundar
                float surfY = baseY + 0.042f;
                if (Physics.Raycast(new Vector3(wx, baseY + 3.0f, wz), Vector3.down, out var hit, 6.0f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)
                    && hit.normal.y > 0.65f
                    && Mathf.Abs(hit.point.y - baseY) < 1.2f)
                {
                    surfY = hit.point.y + 0.042f;
                }

                var pos = new Vector3(wx, surfY, wz);
                var poolGo = RealisticWaterSurfaceLibrary.SpawnCavernWaterPool(
                    poolsRoot,
                    $"CavernWaterPool_{i}",
                    pos,
                    sp.yaw,
                    sp.rx,
                    sp.rz,
                    _cavernWaterMat,
                    wetUnderlayMat);

                // Luz fria sutil de reflexo d'água nas poças principais para o espelho cintilar de verdade no piso
                if (sp.shimmer && poolGo != null && !PerformanceProfile.IsLowSpec)
                {
                    var lg = new GameObject($"WaterShimmerLight_{i}");
                    lg.transform.SetParent(poolGo.transform, false);
                    lg.transform.localPosition = new Vector3(0f, 3.8f, 0f);
                    var light = lg.AddComponent<Light>();
                    light.type = LightType.Point;
                    light.color = new Color(0.32f, 0.90f, 0.86f);
                    light.intensity = 7.5f;
                    light.range = Mathf.Max(sp.rx, sp.rz) * 2.8f + 5f;
                    light.shadows = LightShadows.None;
                    var env = lg.AddComponent<KharDunEnvLight>();
                    env.LightMode = KharDunEnvLight.Mode.CrystalPulse;
                    env.BaseIntensity = 7.5f;
                    env.BaseRange = light.range;
                    env.PulseAmount = 0.10f;
                    env.Priority = 1.1f;
                }

                _waterPools.Add(new CavernWaterPoolBounds { Center = pos, RadiusX = sp.rx, RadiusZ = sp.rz });
                SpawnedCavernWaterPoolCount++;
            }

            if (!isCenarioB && gridC != null)
                BuildSalaoAguasSunkenWaterSheet(gridC, poolsRoot, wetUnderlayMat);

            // Gotas sutis caindo do teto da caverna cobrindo toda a extensão do mapa
            Vector3 dripCenter = isCenarioB
                ? new Vector3(36f, 16f, 25f)
                : new Vector3(KharDunCenarioCGridData.WorldOriginX + KharDunCenarioCGridData.Width * KharDunCenarioCGridData.TileSizeMeters * 0.5f,
                              16f,
                              KharDunCenarioCGridData.WorldOriginZ + KharDunCenarioCGridData.Height * KharDunCenarioCGridData.TileSizeMeters * 0.5f);
            Vector3 dripBox = isCenarioB
                ? new Vector3(46f, 0.5f, 38f)
                : new Vector3(240f, 0.5f, 96f);
            RealisticWaterSurfaceLibrary.CreateCavernWaterDripFX(
                poolsRoot,
                "Cavern_WaterDrips_FX",
                dripCenter,
                dripBox,
                new Color(0.66f, 0.92f, 0.88f, 0.44f),
                maxParticles: isCenarioB ? 12 : 22);
        }

        /// <summary>
        /// Salão Central das Águas Subterrâneas: a bacia rebaixada noroeste (gx 90..96, gy 28..32, elevação 0) vira uma
        /// lâmina d'água contínua de parede a parede do rebaixo, até o fim norte dele (encosta em gx 88..89 / gy 27 a oeste e norte,
        /// na ilha elevada a leste/sul). Mesmo material das poças da caverna (CavernDampEmerald), sem colisor: rasa e andável.
        /// </summary>
        private void BuildSalaoAguasSunkenWaterSheet(KharDunCenarioCGridData grid, Transform parent, Material wetUnderlayMat)
        {
            const int gx0 = 90, gx1 = 96, gy0 = 28, gy1 = 32;
            const float ts = KharDunCenarioCGridData.TileSizeMeters;
            float x0 = KharDunCenarioCGridData.WorldOriginX + gx0 * ts;
            float x1 = KharDunCenarioCGridData.WorldOriginX + (gx1 + 1) * ts;
            float z1 = KharDunCenarioCGridData.WorldOriginZ + (KharDunCenarioCGridData.Height - gy0) * ts;     // borda norte
            float z0 = KharDunCenarioCGridData.WorldOriginZ + (KharDunCenarioCGridData.Height - 1 - gy1) * ts; // borda sul
            float floorY = grid.GetWorldYAt(93, 30);
            float surfY = floorY + 0.042f;

            float sheetW = x1 - x0;
            float sheetL = z1 - z0;
            _salaoWaterMat = RealisticWaterSurfaceLibrary.CreateWaterMaterial(
                RealisticWaterPreset.CavernDampEmerald, "KD_CenarioC_SalaoAguasSheet", useUvEdgeFallback: false);

            var go = new GameObject("CavernWaterSheet_SalaoAguas_BaciaNO");
            go.transform.SetParent(parent, false);
            go.layer = 4;
            float cx = (x0 + x1) * 0.5f, cz = (z0 + z1) * 0.5f;
            go.AddComponent<MeshFilter>().sharedMesh = RealisticWaterSurfaceLibrary.CreateSubdividedWaterMesh(
                "CavernWaterSheet_SalaoAguas_Mesh", sheetW, sheetL, 16, 12);
            var mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = _salaoWaterMat;
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            mr.receiveShadows = false;
            go.transform.rotation = Quaternion.identity;
            go.transform.localScale = Vector3.one;
            go.transform.position = new Vector3(cx, surfY, cz);

            if (wetUnderlayMat != null)
            {
                var wet = GameObject.CreatePrimitive(PrimitiveType.Quad);
                wet.name = "CavernWaterSheet_SalaoAguas_BaciaNO_WetUnderlay";
                wet.transform.SetParent(go.transform, false);
                wet.transform.localPosition = new Vector3(0f, -0.025f, 0f);
                wet.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
                wet.transform.localScale = new Vector3(sheetW * 1.12f, sheetL * 1.12f, 1f);
                var wcol = wet.GetComponent<Collider>();
                if (wcol != null)
                {
                    if (Application.isPlaying) UnityEngine.Object.Destroy(wcol);
                    else UnityEngine.Object.DestroyImmediate(wcol);
                }
                var wmr = wet.GetComponent<MeshRenderer>();
                wmr.sharedMaterial = wetUnderlayMat;
                wmr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                wmr.receiveShadows = false;
            }

            _waterPools.Add(new CavernWaterPoolBounds { Center = new Vector3(cx, surfY, cz), RadiusX = sheetW * 0.5f, RadiusZ = sheetL * 0.5f });
            SpawnedCavernWaterPoolCount++;
        }

        private void Update()
        {
            if ((_cavernWaterMat == null && _salaoWaterMat == null) || _waterPools.Count == 0 || _runtime == null) return;
            var hero = _runtime.HeroTransform;
            if (hero == null) return;

            Vector3 hp = hero.position;
            bool inPool = false;
            float surfY = hp.y;
            for (int i = 0; i < _waterPools.Count; i++)
            {
                var p = _waterPools[i];
                if (Mathf.Abs(hp.y - p.Center.y) > 1.2f) continue;
                float dx = (hp.x - p.Center.x) / Mathf.Max(0.8f, p.RadiusX);
                float dz = (hp.z - p.Center.z) / Mathf.Max(0.8f, p.RadiusZ);
                if (dx * dx + dz * dz <= 0.92f)
                {
                    inPool = true;
                    surfY = p.Center.y;
                    break;
                }
            }
            if (_cavernWaterMat != null)
            {
                _cavernWaterRipples.TickAndPush(Time.deltaTime, _cavernWaterMat, hp, inPool, surfY);
                if (_salaoWaterMat != null)
                    _cavernWaterRipples.PushTo(_salaoWaterMat);
            }
            else if (_salaoWaterMat != null)
            {
                _cavernWaterRipples.TickAndPush(Time.deltaTime, _salaoWaterMat, hp, inPool, surfY);
            }
        }

        private void BuildCavernReflectionProbes(KharDunCenarioCGridData gridC, bool isCenarioB)
        {
            const string probesRootName = "KharDunCavern_ReflectionProbes";
            Transform old = transform.Find(probesRootName);
            if (old != null)
            {
                old.gameObject.SetActive(false);
                old.SetParent(null, false);
                if (Application.isPlaying) Destroy(old.gameObject);
                else DestroyImmediate(old.gameObject);
            }

            var root = new GameObject(probesRootName).transform;
            root.SetParent(transform, false);

            int probeRes = PerformanceProfile.IsLowSpec ? 64 : 128;
            bool canRenderNow = SystemInfo.graphicsDeviceType != GraphicsDeviceType.Null;

            void AddProbe(string probeName, Vector3 pos, Vector3 size, Color bgColor, float intensity)
            {
                var pgo = new GameObject(probeName);
                pgo.transform.SetParent(root, false);
                pgo.transform.position = pos;
                var probe = pgo.AddComponent<ReflectionProbe>();
                probe.mode = ReflectionProbeMode.Realtime;
                probe.refreshMode = ReflectionProbeRefreshMode.ViaScripting;
                probe.timeSlicingMode = ReflectionProbeTimeSlicingMode.IndividualFaces;
                probe.resolution = probeRes;
                probe.hdr = true;
                probe.boxProjection = true;
                probe.size = size;
                probe.center = Vector3.zero;
                probe.clearFlags = ReflectionProbeClearFlags.SolidColor;
                probe.backgroundColor = bgColor;
                probe.intensity = intensity;
                probe.cullingMask = ~(1 << 4); // exclui layer Water para evitar auto-reflexo recursivo
                probe.nearClipPlane = 0.5f;
                probe.farClipPlane = 95f;
                if (canRenderNow)
                    probe.RenderProbe();
            }

            if (isCenarioB)
            {
                AddProbe(
                    "ReflectionProbe_CenarioB",
                    new Vector3(36f, 5.2f, 25f),
                    new Vector3(64f, 18f, 52f),
                    new Color(0.05f, 0.11f, 0.17f, 1f),
                    0.85f);
                return;
            }

            _ = gridC;
            AddProbe(
                "ReflectionProbe_Waters",
                new Vector3(KharDunCenarioCGridData.GridToWorldX(97f), 5.5f, KharDunCenarioCGridData.GridToWorldZ(36f)),
                new Vector3(68f, 20f, 96f),
                new Color(0.05f, 0.14f, 0.16f, 1f),
                0.90f);
            AddProbe(
                "ReflectionProbe_Abyss",
                new Vector3(KharDunCenarioCGridData.GridToWorldX(52f), 5.5f, KharDunCenarioCGridData.GridToWorldZ(36f)),
                new Vector3(64f, 20f, 96f),
                new Color(0.09f, 0.06f, 0.18f, 1f),
                0.90f);
            AddProbe(
                "ReflectionProbe_BossCitadel",
                new Vector3(KharDunCenarioCGridData.GridToWorldX(12f), 6.0f, KharDunCenarioCGridData.GridToWorldZ(36f)),
                new Vector3(44f, 22f, 76f),
                new Color(0.18f, 0.07f, 0.04f, 1f),
                0.85f);
        }

        private Transform ResetOrCreatePhysicalCollidersRoot(int obstacleLayer)
        {
            for (int i = transform.childCount - 1; i >= 0; i--)
            {
                var child = transform.GetChild(i);
                if (child == null || child.name != PhysicalCollidersRootName) continue;
                child.gameObject.SetActive(false);
                child.SetParent(null, false);
                if (Application.isPlaying) Destroy(child.gameObject);
                else DestroyImmediate(child.gameObject);
            }

            var rootGo = new GameObject(PhysicalCollidersRootName);
            rootGo.layer = obstacleLayer;
            rootGo.transform.SetParent(transform, false);
            return rootGo.transform;
        }

        private void BuildChunkedCavernCliffs(
            int width,
            int height,
            float tileSize,
            float originX,
            float originZ,
            bool[,] isWall,
            bool[,] isWalkable,
            Material wallMat,
            List<Renderer> faderRenderers,
            Transform physCollidersRoot,
            int obstacleLayer)
        {
            var chunksParent = new GameObject("CavernHighWallChunks").transform;
            chunksParent.SetParent(transform, false);

            int chunksX = Mathf.CeilToInt(width / (float)ChunkSizeCells);
            int chunksY = Mathf.CeilToInt(height / (float)ChunkSizeCells);

            for (int cy = 0; cy < chunksY; cy++)
            for (int cx = 0; cx < chunksX; cx++)
            {
                int x0 = cx * ChunkSizeCells;
                int x1 = Mathf.Min(width - 1, x0 + ChunkSizeCells - 1);
                int y0 = cy * ChunkSizeCells;
                int y1 = Mathf.Min(height - 1, y0 + ChunkSizeCells - 1);

                var mesh = BuildCliffChunkMesh(width, height, tileSize, originX, originZ, isWall, x0, x1, y0, y1, out float maxTopY);
                if (mesh == null) continue;

                if (maxTopY > MaxBuiltWallTopY) MaxBuiltWallTopY = maxTopY;

                var chunkGo = new GameObject($"CavernWallChunk_{cx:00}_{cy:00}");
                chunkGo.layer = KharDunEdgeOccluderFader.OccluderLayer;
                chunkGo.transform.SetParent(chunksParent, false);

                var mf = chunkGo.AddComponent<MeshFilter>();
                mf.sharedMesh = mesh;

                var mr = chunkGo.AddComponent<MeshRenderer>();
                mr.sharedMaterial = wallMat;
                mr.shadowCastingMode = ShadowCastingMode.On;
                mr.receiveShadows = true;

                // Collider visual na layer 2 (IgnoreRaycast) usado exclusivamente pelo KharDunEdgeOccluderFader
                var mc = chunkGo.AddComponent<MeshCollider>();
                mc.sharedMesh = mesh;

                // Bloqueador físico espelhado na layer WorldObstacle (6) sem MeshRenderer para colisão, navgrid, LoS e câmera
                var colGo = new GameObject($"CavernWallChunkCol_{cx:00}_{cy:00}");
                colGo.layer = obstacleLayer;
                colGo.transform.SetParent(physCollidersRoot, false);
                colGo.transform.SetPositionAndRotation(chunkGo.transform.position, chunkGo.transform.rotation);
                var physMc = colGo.AddComponent<MeshCollider>();
                physMc.sharedMesh = mesh;
                physMc.convex = false;
                physMc.isTrigger = false;

                faderRenderers.Add(mr);
                BuiltWallChunkCount++;
            }
        }

        private struct CellCliffProfile
        {
            public float Wx0, Wx1, Wz0, Wz1;
            public float H00, H10, H11, H01;
            public float Low00, Low10, Low11, Low01;
            public float High00, High10, High11, High01;
            public float CellMaxTopY;
            public bool SolidWest, SolidEast, SolidNorth, SolidSouth;
            public float SJut1W, SJut2W, SJut1E, SJut2E;
            public float NJut1E, NJut2E, NJut1W, NJut2W;
            public float WJut1N, WJut2N, WJut1S, WJut2S;
            public float EJut1S, EJut2S, EJut1N, EJut2N;
        }

        private static CellCliffProfile AddCellExposedFaces(
            int x,
            int y,
            int width,
            int height,
            float tileSize,
            float originX,
            float originZ,
            bool[,] isWall,
            float baseY,
            float uvScale,
            float lowStrataAmp,
            float highStrataAmp,
            List<Vector3> verts,
            List<Vector2> uvs,
            List<int> tris)
        {
            CellCliffProfile p = default;
            p.Wx0 = originX + x * tileSize;
            p.Wx1 = p.Wx0 + tileSize;
            // Grid Y cresce para o sul; mundo Z cresce para o norte
            p.Wz0 = originZ + (height - 1 - y) * tileSize;
            p.Wz1 = p.Wz0 + tileSize;

            // Alturas 100% determinísticas por vértice de grade compartilhado (zero rasgos verticais entre tiles/chunks!)
            p.H00 = VertexTopY(x, y, width, height);
            p.H10 = VertexTopY(x + 1, y, width, height);
            p.H11 = VertexTopY(x + 1, y + 1, width, height);
            p.H01 = VertexTopY(x, y + 1, width, height);
            p.CellMaxTopY = Mathf.Max(Mathf.Max(p.H00, p.H10), Mathf.Max(p.H11, p.H01));

            p.Low00 = Mathf.Lerp(baseY, p.H00, 0.30f);
            p.Low10 = Mathf.Lerp(baseY, p.H10, 0.30f);
            p.Low11 = Mathf.Lerp(baseY, p.H11, 0.30f);
            p.Low01 = Mathf.Lerp(baseY, p.H01, 0.30f);

            p.High00 = Mathf.Lerp(baseY, p.H00, 0.66f);
            p.High10 = Mathf.Lerp(baseY, p.H10, 0.66f);
            p.High11 = Mathf.Lerp(baseY, p.H11, 0.66f);
            p.High01 = Mathf.Lerp(baseY, p.H01, 0.66f);

            p.SolidWest = IsWallAt(isWall, width, height, x - 1, y);
            p.SolidEast = IsWallAt(isWall, width, height, x + 1, y);
            p.SolidNorth = IsWallAt(isWall, width, height, x, y - 1);
            p.SolidSouth = IsWallAt(isWall, width, height, x, y + 1);

            // Face superior (cobre o teto dos blocos de rocha — emite sempre para fechar silhueta acima da câmera)
            AddQuad(verts, uvs, tris,
                new Vector3(p.Wx0, p.H01, p.Wz0),
                new Vector3(p.Wx0, p.H00, p.Wz1),
                new Vector3(p.Wx1, p.H10, p.Wz1),
                new Vector3(p.Wx1, p.H11, p.Wz0),
                uvScale, isHorizontal: true);

            // Deslocamentos compartilhados de estratos nas faces expostas (reaproveitados nas tampas de borda do chunk
            // para vedação 100% estanque sem entalhes nem frestas quando o chunk vizinho é ocultado).
            if (!p.SolidSouth) // Face virada para -Z (sul)
            {
                bool straightW = p.SolidWest && !IsWallAt(isWall, width, height, x - 1, y + 1);
                bool straightE = p.SolidEast && !IsWallAt(isWall, width, height, x + 1, y + 1);
                p.SJut1W = straightW ? FaceStrataJitter(x, y + 1, 1) * lowStrataAmp : 0f;
                p.SJut2W = straightW ? FaceStrataJitter(x, y + 1, 11) * highStrataAmp : 0f;
                p.SJut1E = straightE ? FaceStrataJitter(x + 1, y + 1, 1) * lowStrataAmp : 0f;
                p.SJut2E = straightE ? FaceStrataJitter(x + 1, y + 1, 11) * highStrataAmp : 0f;
                AddCliffFaceThreeTier(verts, uvs, tris,
                    new Vector3(p.Wx0, baseY, p.Wz0), new Vector3(p.Wx1, baseY, p.Wz0),
                    new Vector3(p.Wx0, p.Low01, p.Wz0 - p.SJut1W), new Vector3(p.Wx1, p.Low11, p.Wz0 - p.SJut1E),
                    new Vector3(p.Wx0, p.High01, p.Wz0 - p.SJut2W), new Vector3(p.Wx1, p.High11, p.Wz0 - p.SJut2E),
                    new Vector3(p.Wx0, p.H01, p.Wz0), new Vector3(p.Wx1, p.H11, p.Wz0), uvScale);
            }
            if (!p.SolidNorth) // Face virada para +Z (norte)
            {
                bool straightE = p.SolidEast && !IsWallAt(isWall, width, height, x + 1, y - 1);
                bool straightW = p.SolidWest && !IsWallAt(isWall, width, height, x - 1, y - 1);
                p.NJut1E = straightE ? FaceStrataJitter(x + 1, y, 2) * lowStrataAmp : 0f;
                p.NJut2E = straightE ? FaceStrataJitter(x + 1, y, 12) * highStrataAmp : 0f;
                p.NJut1W = straightW ? FaceStrataJitter(x, y, 2) * lowStrataAmp : 0f;
                p.NJut2W = straightW ? FaceStrataJitter(x, y, 12) * highStrataAmp : 0f;
                AddCliffFaceThreeTier(verts, uvs, tris,
                    new Vector3(p.Wx1, baseY, p.Wz1), new Vector3(p.Wx0, baseY, p.Wz1),
                    new Vector3(p.Wx1, p.Low10, p.Wz1 + p.NJut1E), new Vector3(p.Wx0, p.Low00, p.Wz1 + p.NJut1W),
                    new Vector3(p.Wx1, p.High10, p.Wz1 + p.NJut2E), new Vector3(p.Wx0, p.High00, p.Wz1 + p.NJut2W),
                    new Vector3(p.Wx1, p.H10, p.Wz1), new Vector3(p.Wx0, p.H00, p.Wz1), uvScale);
            }
            if (!p.SolidWest) // Face virada para -X (oeste)
            {
                bool straightN = p.SolidNorth && !IsWallAt(isWall, width, height, x - 1, y - 1);
                bool straightS = p.SolidSouth && !IsWallAt(isWall, width, height, x - 1, y + 1);
                p.WJut1N = straightN ? FaceStrataJitter(x, y, 3) * lowStrataAmp : 0f;
                p.WJut2N = straightN ? FaceStrataJitter(x, y, 13) * highStrataAmp : 0f;
                p.WJut1S = straightS ? FaceStrataJitter(x, y + 1, 3) * lowStrataAmp : 0f;
                p.WJut2S = straightS ? FaceStrataJitter(x, y + 1, 13) * highStrataAmp : 0f;
                AddCliffFaceThreeTier(verts, uvs, tris,
                    new Vector3(p.Wx0, baseY, p.Wz1), new Vector3(p.Wx0, baseY, p.Wz0),
                    new Vector3(p.Wx0 - p.WJut1N, p.Low00, p.Wz1), new Vector3(p.Wx0 - p.WJut1S, p.Low01, p.Wz0),
                    new Vector3(p.Wx0 - p.WJut2N, p.High00, p.Wz1), new Vector3(p.Wx0 - p.WJut2S, p.High01, p.Wz0),
                    new Vector3(p.Wx0, p.H00, p.Wz1), new Vector3(p.Wx0, p.H01, p.Wz0), uvScale);
            }
            if (!p.SolidEast) // Face virada para +X (leste)
            {
                bool straightS = p.SolidSouth && !IsWallAt(isWall, width, height, x + 1, y + 1);
                bool straightN = p.SolidNorth && !IsWallAt(isWall, width, height, x + 1, y - 1);
                p.EJut1S = straightS ? FaceStrataJitter(x + 1, y + 1, 4) * lowStrataAmp : 0f;
                p.EJut2S = straightS ? FaceStrataJitter(x + 1, y + 1, 14) * highStrataAmp : 0f;
                p.EJut1N = straightN ? FaceStrataJitter(x + 1, y, 4) * lowStrataAmp : 0f;
                p.EJut2N = straightN ? FaceStrataJitter(x + 1, y, 14) * highStrataAmp : 0f;
                AddCliffFaceThreeTier(verts, uvs, tris,
                    new Vector3(p.Wx1, baseY, p.Wz0), new Vector3(p.Wx1, baseY, p.Wz1),
                    new Vector3(p.Wx1 + p.EJut1S, p.Low11, p.Wz0), new Vector3(p.Wx1 + p.EJut1N, p.Low10, p.Wz1),
                    new Vector3(p.Wx1 + p.EJut2S, p.High11, p.Wz0), new Vector3(p.Wx1 + p.EJut2N, p.High10, p.Wz1),
                    new Vector3(p.Wx1, p.H11, p.Wz0), new Vector3(p.Wx1, p.H10, p.Wz1), uvScale);
            }

            return p;
        }

        private static Mesh BuildCliffChunkMesh(
            int width,
            int height,
            float tileSize,
            float originX,
            float originZ,
            bool[,] isWall,
            int x0,
            int x1,
            int y0,
            int y1,
            out float chunkMaxTopY)
        {
            chunkMaxTopY = 0f;
            var verts = new List<Vector3>(1024);
            var uvs = new List<Vector2>(1024);
            var tris = new List<int>(2048);
            var isCapVertex = new List<bool>(1024);

            const float baseY = -4.2f;
            const float uvScale = 0.22f;
            const float lowStrataAmp = 0.22f;
            const float highStrataAmp = 0.28f;

            for (int x = x0; x <= x1; x++)
            for (int y = y0; y <= y1; y++)
            {
                if (!isWall[x, y]) continue;

                int faceStart = verts.Count;
                CellCliffProfile p = AddCellExposedFaces(
                    x, y, width, height, tileSize, originX, originZ, isWall,
                    baseY, uvScale, lowStrataAmp, highStrataAmp,
                    verts, uvs, tris);
                if (p.CellMaxTopY > chunkMaxTopY) chunkMaxTopY = p.CellMaxTopY;
                MarkCapFlags(isCapVertex, verts.Count - faceStart, isCap: false);

                // Tampas internas herméticas nas fronteiras do chunk: sempre em 3 estratos para eliminar T-junctions
                // verticais contra faces expostas e tampas vizinhas quando o chunk adjacente é ocultado.
                int capStart = verts.Count;
                if (x == x0 && p.SolidWest)
                {
                    AddCliffFaceThreeTier(verts, uvs, tris,
                        new Vector3(p.Wx0, baseY, p.Wz1), new Vector3(p.Wx0, baseY, p.Wz0),
                        new Vector3(p.Wx0, p.Low00, p.Wz1 + p.NJut1W), new Vector3(p.Wx0, p.Low01, p.Wz0 - p.SJut1W),
                        new Vector3(p.Wx0, p.High00, p.Wz1 + p.NJut2W), new Vector3(p.Wx0, p.High01, p.Wz0 - p.SJut2W),
                        new Vector3(p.Wx0, p.H00, p.Wz1), new Vector3(p.Wx0, p.H01, p.Wz0), uvScale);
                }
                if (x == x1 && p.SolidEast)
                {
                    AddCliffFaceThreeTier(verts, uvs, tris,
                        new Vector3(p.Wx1, baseY, p.Wz0), new Vector3(p.Wx1, baseY, p.Wz1),
                        new Vector3(p.Wx1, p.Low11, p.Wz0 - p.SJut1E), new Vector3(p.Wx1, p.Low10, p.Wz1 + p.NJut1E),
                        new Vector3(p.Wx1, p.High11, p.Wz0 - p.SJut2E), new Vector3(p.Wx1, p.High10, p.Wz1 + p.NJut2E),
                        new Vector3(p.Wx1, p.H11, p.Wz0), new Vector3(p.Wx1, p.H10, p.Wz1), uvScale);
                }
                if (y == y0 && p.SolidNorth)
                {
                    AddCliffFaceThreeTier(verts, uvs, tris,
                        new Vector3(p.Wx1, baseY, p.Wz1), new Vector3(p.Wx0, baseY, p.Wz1),
                        new Vector3(p.Wx1 + p.EJut1N, p.Low10, p.Wz1), new Vector3(p.Wx0 - p.WJut1N, p.Low00, p.Wz1),
                        new Vector3(p.Wx1 + p.EJut2N, p.High10, p.Wz1), new Vector3(p.Wx0 - p.WJut2N, p.High00, p.Wz1),
                        new Vector3(p.Wx1, p.H10, p.Wz1), new Vector3(p.Wx0, p.H00, p.Wz1), uvScale);
                }
                if (y == y1 && p.SolidSouth)
                {
                    AddCliffFaceThreeTier(verts, uvs, tris,
                        new Vector3(p.Wx0, baseY, p.Wz0), new Vector3(p.Wx1, baseY, p.Wz0),
                        new Vector3(p.Wx0 - p.WJut1S, p.Low01, p.Wz0), new Vector3(p.Wx1 + p.EJut1S, p.Low11, p.Wz0),
                        new Vector3(p.Wx0 - p.WJut2S, p.High01, p.Wz0), new Vector3(p.Wx1 + p.EJut2S, p.High11, p.Wz0),
                        new Vector3(p.Wx0, p.H01, p.Wz0), new Vector3(p.Wx1, p.H11, p.Wz0), uvScale);
                }
                if (verts.Count > capStart)
                    MarkCapFlags(isCapVertex, verts.Count - capStart, isCap: true);
            }

            if (verts.Count == 0) return null;

            // Faces expostas do anel vizinho (1 célula em volta, incluindo diagonais) alimentam a suavização global
            // de normais para eliminar costuras de iluminação e quinas de 90° nas bordas entre chunks adjacentes.
            var haloVerts = new List<Vector3>(512);
            var haloUvs = new List<Vector2>(512);
            var haloTris = new List<int>(768);
            int hx0 = Mathf.Max(0, x0 - 1);
            int hx1 = Mathf.Min(width - 1, x1 + 1);
            int hy0 = Mathf.Max(0, y0 - 1);
            int hy1 = Mathf.Min(height - 1, y1 + 1);
            for (int nx = hx0; nx <= hx1; nx++)
            for (int ny = hy0; ny <= hy1; ny++)
            {
                if (nx >= x0 && nx <= x1 && ny >= y0 && ny <= y1) continue;
                if (!isWall[nx, ny]) continue;
                AddCellExposedFaces(
                    nx, ny, width, height, tileSize, originX, originZ, isWall,
                    baseY, uvScale, lowStrataAmp, highStrataAmp,
                    haloVerts, haloUvs, haloTris);
            }

            var mesh = new Mesh
            {
                name = $"PD_CavernHighCliff_{x0}_{y0}",
                indexFormat = verts.Count > 65000 ? IndexFormat.UInt32 : IndexFormat.UInt16
            };
            mesh.SetVertices(verts);
            mesh.SetUVs(0, uvs);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateNormals();
            SmoothSharedPositionNormals(mesh, isCapVertex, haloVerts, haloTris);
            mesh.RecalculateTangents(); // ESSENCIAL para o normal map desenhar relevo real nos paredões!
            mesh.RecalculateBounds();
            return mesh;
        }

        private static void MarkCapFlags(List<bool> isCapVertex, int count, bool isCap)
        {
            for (int i = 0; i < count; i++)
                isCapVertex.Add(isCap);
        }

        private static Vector3Int QuantizePositionKey(Vector3 v)
        {
            return new Vector3Int(
                Mathf.RoundToInt(v.x * 1000f),
                Mathf.RoundToInt(v.y * 1000f),
                Mathf.RoundToInt(v.z * 1000f));
        }

        private static Vector3[] ComputePerQuadVertexNormals(List<Vector3> verts, List<int> tris)
        {
            var normals = new Vector3[verts.Count];
            for (int t = 0; t + 2 < tris.Count; t += 3)
            {
                int i0 = tris[t];
                int i1 = tris[t + 1];
                int i2 = tris[t + 2];
                Vector3 fn = Vector3.Cross(verts[i1] - verts[i0], verts[i2] - verts[i0]);
                normals[i0] += fn;
                normals[i1] += fn;
                normals[i2] += fn;
            }
            for (int i = 0; i < normals.Length; i++)
            {
                float sq = normals[i].sqrMagnitude;
                normals[i] = sq > 1e-12f ? normals[i] / Mathf.Sqrt(sq) : Vector3.up;
            }
            return normals;
        }

        /// <summary>
        /// Suaviza normais de vértices que compartilham a mesma posição (quantizada em 1 mm), incluindo as faces
        /// expostas do halo de 1 célula dos chunks vizinhos: envolve a luz suavemente em quinas verticais de 90°
        /// e entre estratos, mantendo arestas do topo e tampas internas de borda de chunk limpas (zero costura
        /// de iluminação na fronteira de chunk).
        /// </summary>
        private static void SmoothSharedPositionNormals(
            Mesh mesh,
            List<bool> isCapVertex,
            List<Vector3> haloVerts = null,
            List<int> haloTris = null)
        {
            Vector3[] verts = mesh.vertices;
            Vector3[] normals = mesh.normals;
            if (verts == null || normals == null || verts.Length != normals.Length || verts.Length == 0) return;

            var buckets = new Dictionary<Vector3Int, List<Vector3>>(verts.Length);
            var indexBuckets = new Dictionary<Vector3Int, List<int>>(verts.Length);
            for (int i = 0; i < verts.Length; i++)
            {
                if (isCapVertex != null && i < isCapVertex.Count && isCapVertex[i]) continue;
                var key = QuantizePositionKey(verts[i]);
                if (!indexBuckets.TryGetValue(key, out var idxList))
                {
                    idxList = new List<int>(4);
                    indexBuckets[key] = idxList;
                    buckets[key] = new List<Vector3>(8);
                }
                idxList.Add(i);
                buckets[key].Add(normals[i]);
            }

            if (haloVerts != null && haloTris != null && haloVerts.Count > 0 && haloTris.Count > 0)
            {
                Vector3[] haloNormals = ComputePerQuadVertexNormals(haloVerts, haloTris);
                for (int i = 0; i < haloVerts.Count; i++)
                {
                    var key = QuantizePositionKey(haloVerts[i]);
                    if (buckets.TryGetValue(key, out var normList))
                        normList.Add(haloNormals[i]);
                }
            }

            var smoothed = new Vector3[normals.Length];
            System.Array.Copy(normals, smoothed, normals.Length);

            foreach (var kv in indexBuckets)
            {
                var idxGroup = kv.Value;
                var normGroup = buckets[kv.Key];
                if (normGroup.Count < 2) continue;

                for (int a = 0; a < idxGroup.Count; a++)
                {
                    int ia = idxGroup[a];
                    Vector3 na = normals[ia];
                    Vector3 sum = Vector3.zero;
                    bool wallA = Mathf.Abs(na.y) < 0.72f;
                    for (int b = 0; b < normGroup.Count; b++)
                    {
                        Vector3 nb = normGroup[b];
                        bool wallB = Mathf.Abs(nb.y) < 0.72f;
                        float minDot = (wallA && wallB) ? -0.05f : 0.25f;
                        if (Vector3.Dot(na, nb) >= minDot)
                            sum += nb;
                    }
                    if (sum.sqrMagnitude > 1e-6f)
                        smoothed[ia] = sum.normalized;
                }
            }

            mesh.normals = smoothed;
        }

        private static bool IsWallAt(bool[,] isWall, int width, int height, int x, int y)
            => x >= 0 && y >= 0 && x < width && y < height && isWall[x, y];

        private static float VertexTopY(int vx, int vy, int width, int height)
        {
            bool perimeter = vx <= 2 || vx >= width - 2 || vy <= 2 || vy >= height - 2;
            float baseH = perimeter ? PerimeterWallHeightMeters : (InteriorWallMinHeightMeters + InteriorWallMaxHeightMeters) * 0.5f;
            float h = baseH + (Hash01(vx, vy, 73) - 0.35f) * 3.8f;
            return perimeter ? Mathf.Max(PerimeterWallHeightMeters, h) : h;
        }

        private static float FaceStrataJitter(int vx, int vy, int salt)
        {
            float n = (Hash01(vx, vy, salt * 31) - 0.5f) * 2f;
            float wave = Mathf.Sin((vx * 0.63f + vy * 0.47f) + salt * 1.17f) * 0.35f;
            return Mathf.Clamp(n * 0.65f + wave, -1f, 1f);
        }

        private static float Hash01(int x, int y, int salt)
        {
            uint h = (uint)(x * 374761393 + y * 668265263 + salt * 1442695041);
            h = (h ^ (h >> 13)) * 1274126177u;
            h ^= h >> 16;
            return (h & 0xFFFFu) / 65535f;
        }

        private static void AddCliffFaceThreeTier(
            List<Vector3> verts,
            List<Vector2> uvs,
            List<int> tris,
            Vector3 b0, Vector3 b1,
            Vector3 l0, Vector3 l1,
            Vector3 u0, Vector3 u1,
            Vector3 t0, Vector3 t1,
            float uvScale)
        {
            AddQuad(verts, uvs, tris, b0, l0, l1, b1, uvScale, isHorizontal: false);
            AddQuad(verts, uvs, tris, l0, u0, u1, l1, uvScale, isHorizontal: false);
            AddQuad(verts, uvs, tris, u0, t0, t1, u1, uvScale, isHorizontal: false);
        }

        private static void AddQuad(
            List<Vector3> verts,
            List<Vector2> uvs,
            List<int> tris,
            Vector3 v0,
            Vector3 v1,
            Vector3 v2,
            Vector3 v3,
            float uvScale,
            bool isHorizontal)
        {
            int i0 = verts.Count;
            verts.Add(v0);
            verts.Add(v1);
            verts.Add(v2);
            verts.Add(v3);

            if (isHorizontal)
            {
                uvs.Add(new Vector2(v0.x * uvScale, v0.z * uvScale));
                uvs.Add(new Vector2(v1.x * uvScale, v1.z * uvScale));
                uvs.Add(new Vector2(v2.x * uvScale, v2.z * uvScale));
                uvs.Add(new Vector2(v3.x * uvScale, v3.z * uvScale));
            }
            else
            {
                uvs.Add(new Vector2((v0.x + v0.z) * uvScale, v0.y * uvScale));
                uvs.Add(new Vector2((v1.x + v1.z) * uvScale, v1.y * uvScale));
                uvs.Add(new Vector2((v2.x + v2.z) * uvScale, v2.y * uvScale));
                uvs.Add(new Vector2((v3.x + v3.z) * uvScale, v3.y * uvScale));
            }

            tris.Add(i0 + 0); tris.Add(i0 + 1); tris.Add(i0 + 2);
            tris.Add(i0 + 0); tris.Add(i0 + 2); tris.Add(i0 + 3);
        }

        public const float ObsidianCliffLocalMaxRadiusMeters = 1.131f;

        /// <summary>Limita a escala XZ da formação de obsidiana para que a base jamais invada tiles andáveis.</summary>
        public static float ComputeSafeObsidianCliffScale(
            float desiredScale,
            float minWalkableEdgeDistMeters,
            float localMaxHorizontalRadius = ObsidianCliffLocalMaxRadiusMeters,
            float edgeMarginMeters = 0.15f)
        {
            if (localMaxHorizontalRadius <= 0.001f) return 0f;
            float maxSafe = (minWalkableEdgeDistMeters - edgeMarginMeters) / localMaxHorizontalRadius;
            if (maxSafe < 1.35f) return 0f;
            return Mathf.Min(desiredScale, maxSafe);
        }

        private void SpawnObsidianCliffAccents(
            int width,
            int height,
            float tileSize,
            float originX,
            float originZ,
            bool[,] isWall,
            bool[,] isWalkable,
            bool isCenarioB,
            KharDunCenarioBGridData gridB,
            KharDunCenarioCGridData gridC,
            List<Renderer> faderRenderers,
            Transform physCollidersRoot,
            int obstacleLayer)
        {
            var cliffPrefab = Resources.Load<GameObject>(ObsidianCliffResourcePath);
            if (cliffPrefab == null) return;

            var parent = new GameObject("CavernObsidianCliffAccents").transform;
            parent.SetParent(transform, false);

            Material cliffMat = CreateCavernRockAccentMaterial(isCenarioB);

            // Espaça formações de obsidiana com veios cristalinos ao longo dos paredões expostos (quebra silhueta reta!)
            // No Cenário C, mantém a Cidade do Koor e o corredor de entrada 100% limpos (sem blocos rochosos aleatórios).
            int step = width > 100 ? 8 : 4;
            float spawnChance = isCenarioB ? 0.66f : 0.38f;
            for (int x = 2; x < width - 2; x += step)
            for (int y = 2; y < height - 2; y += step)
            {
                if (!isWall[x, y]) continue;
                if (!isCenarioB && x >= 143 && y >= 26 && y <= 57) continue;
                bool nearWalkable = false;
                for (int dx = -2; dx <= 2 && !nearWalkable; dx++)
                for (int dy = -2; dy <= 2 && !nearWalkable; dy++)
                {
                    int nx = x + dx, ny = y + dy;
                    if (nx >= 0 && ny >= 0 && nx < width && ny < height && isWalkable[nx, ny])
                        nearWalkable = true;
                }
                if (!nearWalkable) continue;
                if (Hash01(x, y, 503) > spawnChance) continue;

                bool solidCore = isWall[x - 1, y] && isWall[x + 1, y] && isWall[x, y - 1] && isWall[x, y + 1];
                if (!solidCore) continue;

                float jitterX = (Hash01(x, y, 701) - 0.5f) * tileSize * 0.80f;
                float jitterZ = (Hash01(x, y, 709) - 0.5f) * tileSize * 0.80f;
                float wx = originX + (x + 0.5f) * tileSize + jitterX;
                float wz = originZ + ((height - 1) - y + 0.5f) * tileSize + jitterZ;

                // Mede a distância real até a borda do tile andável mais próximo para zero invasão no piso
                // e captura a altura real do piso adjacente para aterrar a base da rocha sem flutuar nem enterrar demais.
                float minWalkEdgeDist = float.MaxValue;
                float nearestWalkY = 0.45f;
                for (int ux = Mathf.Max(0, x - 5); ux <= Mathf.Min(width - 1, x + 5); ux++)
                for (int uy = Mathf.Max(0, y - 5); uy <= Mathf.Min(height - 1, y + 5); uy++)
                {
                    if (!isWalkable[ux, uy]) continue;
                    float tx0 = originX + ux * tileSize;
                    float tx1 = tx0 + tileSize;
                    float tz0 = originZ + ((height - 1) - uy) * tileSize;
                    float tz1 = tz0 + tileSize;
                    float cx = Mathf.Clamp(wx, tx0, tx1);
                    float cz = Mathf.Clamp(wz, tz0, tz1);
                    float dist = Vector2.Distance(new Vector2(wx, wz), new Vector2(cx, cz));
                    if (dist < minWalkEdgeDist)
                    {
                        minWalkEdgeDist = dist;
                        if (isCenarioB && gridB != null)
                            nearestWalkY = gridB.GetWorldYAt(ux, uy);
                        else if (!isCenarioB && gridC != null)
                            nearestWalkY = gridC.GetWorldYAt(ux, uy);
                    }
                }

                // Escala QUASE uniforme: o UV da malha foi desenhado para ~1:1:1. A escala antiga (xz = 0,42-0,58 x altura)
                // esticava a textura 1,7-2,4x na vertical (borrao/risco ciano) e dobrava a emissiva. Estiramento maximo 1,22x.
                float scaleJitter = Mathf.Lerp(0.80f, 1.20f, Hash01(x, y, 733));
                float desiredXzScale = Mathf.Lerp(CliffUniformScaleMin, CliffUniformScaleMax, Hash01(x, y, 809)) * scaleJitter;
                float xzScale = ComputeSafeObsidianCliffScale(desiredXzScale, minWalkEdgeDist);
                if (xzScale <= 0f) continue;
                float hScale = xzScale * Mathf.Lerp(1.0f, CliffMaxVerticalStretch, Hash01(x, y, 911));
                float yaw = Hash01(x, y, 613) * 360f;

                var inst = Instantiate(cliffPrefab, parent);
                inst.name = $"ObsidianCliff_{x}_{y}";
                inst.layer = KharDunEdgeOccluderFader.OccluderLayer;
                inst.transform.position = new Vector3(wx, nearestWalkY - 0.65f, wz);
                inst.transform.rotation = Quaternion.Euler(0f, yaw, 0f);
                inst.transform.localScale = new Vector3(xzScale, hScale, xzScale);

                foreach (var tr in inst.GetComponentsInChildren<Transform>(true))
                    tr.gameObject.layer = KharDunEdgeOccluderFader.OccluderLayer;

                foreach (var col in inst.GetComponentsInChildren<Collider>(true))
                {
                    col.enabled = false;
                    if (Application.isPlaying) Destroy(col);
                    else DestroyImmediate(col);
                }

                var renderers = inst.GetComponentsInChildren<Renderer>(true);
                float minWorldY = float.MaxValue;
                bool hasWorldMinY = false;
                for (int i = 0; i < renderers.Length; i++)
                {
                    var r = renderers[i];
                    if (r == null) continue;
                    var mf = r.GetComponent<MeshFilter>();
                    if (mf != null && mf.sharedMesh != null)
                    {
                        Bounds mb = mf.sharedMesh.bounds;
                        Matrix4x4 l2w = r.transform.localToWorldMatrix;
                        Vector3 c = mb.center;
                        Vector3 e = mb.extents;
                        for (int sx = -1; sx <= 1; sx += 2)
                        for (int sy = -1; sy <= 1; sy += 2)
                        for (int sz = -1; sz <= 1; sz += 2)
                        {
                            float wy = l2w.MultiplyPoint3x4(new Vector3(c.x + sx * e.x, c.y + sy * e.y, c.z + sz * e.z)).y;
                            if (wy < minWorldY) minWorldY = wy;
                        }
                        hasWorldMinY = true;
                    }
                    else
                    {
                        float wy = r.bounds.min.y;
                        if (wy < minWorldY) minWorldY = wy;
                        hasWorldMinY = true;
                    }
                }
                if (hasWorldMinY)
                {
                    float targetMinY = nearestWalkY - 0.65f;
                    Vector3 pos = inst.transform.position;
                    pos.y += targetMinY - minWorldY;
                    inst.transform.position = pos;
                }

                Transform cliffColParent = physCollidersRoot;
                int validRendererCount = 0;
                for (int i = 0; i < renderers.Length; i++)
                    if (renderers[i] != null) validRendererCount++;
                if (validRendererCount > 1)
                {
                    var groupGo = new GameObject($"ObsidianCliffCol_{x}_{y}");
                    groupGo.layer = obstacleLayer;
                    groupGo.transform.SetParent(physCollidersRoot, false);
                    cliffColParent = groupGo.transform;
                }

                Vector3 parentLossy = cliffColParent.lossyScale;
                for (int i = 0; i < renderers.Length; i++)
                {
                    var r = renderers[i];
                    if (r == null) continue;
                    if (cliffMat != null) r.sharedMaterial = cliffMat;
                    r.shadowCastingMode = ShadowCastingMode.On;
                    r.receiveShadows = true;

                    // Collider visual na layer 2 (IgnoreRaycast) usado exclusivamente pelo KharDunEdgeOccluderFader
                    var bc = r.gameObject.AddComponent<BoxCollider>();
                    bc.isTrigger = false;
                    var mf = r.GetComponent<MeshFilter>();
                    if (mf != null && mf.sharedMesh != null)
                    {
                        bc.center = mf.sharedMesh.bounds.center;
                        bc.size = mf.sharedMesh.bounds.size;
                    }

                    // Bloqueador físico espelhado na layer WorldObstacle (6) sem MeshRenderer
                    var colGo = new GameObject(validRendererCount > 1 ? $"ObsidianCliffCol_{x}_{y}_{i}" : $"ObsidianCliffCol_{x}_{y}");
                    colGo.layer = obstacleLayer;
                    colGo.transform.SetParent(cliffColParent, false);
                    colGo.transform.SetPositionAndRotation(r.transform.position, r.transform.rotation);
                    Vector3 rLossy = r.transform.lossyScale;
                    colGo.transform.localScale = new Vector3(
                        Mathf.Abs(parentLossy.x) > 1e-5f ? rLossy.x / parentLossy.x : rLossy.x,
                        Mathf.Abs(parentLossy.y) > 1e-5f ? rLossy.y / parentLossy.y : rLossy.y,
                        Mathf.Abs(parentLossy.z) > 1e-5f ? rLossy.z / parentLossy.z : rLossy.z);
                    var physBc = colGo.AddComponent<BoxCollider>();
                    physBc.isTrigger = false;
                    physBc.center = bc.center;
                    physBc.size = bc.size;

                    faderRenderers.Add(r);
                }

                SpawnedObsidianCliffCount++;
            }
        }

        private static void ComputeAbyssBounds(
            int width,
            int height,
            float tileSize,
            float originX,
            float originZ,
            bool isCenarioB,
            out Vector3 center,
            out Vector3 size)
        {
            float mapW = width * tileSize;
            float mapH = height * tileSize;
            float minX = isCenarioB ? originX - 160f : Mathf.Min(originX - 160f, -280f);
            float maxX = isCenarioB ? originX + mapW + 160f : Mathf.Max(originX + mapW + 160f, 180f);
            float minZ = isCenarioB ? originZ - 160f : Mathf.Min(originZ - 160f, -120f);
            float maxZ = isCenarioB ? originZ + mapH + 160f : Mathf.Max(originZ + mapH + 160f, 180f);
            center = new Vector3((minX + maxX) * 0.5f, -5.8f, (minZ + maxZ) * 0.5f);
            size = new Vector3(maxX - minX, 0.5f, maxZ - minZ);
        }

        private void BuildOuterCavernHorizonEnclosure(
            int width,
            int height,
            float tileSize,
            float originX,
            float originZ,
            Material wallMat,
            Material darkVoidMat,
            Vector3 abyssCenter,
            Vector3 abyssSize)
        {
            var ringRoot = new GameObject("CavernOuterHorizonEnclosure").transform;
            ringRoot.SetParent(transform, false);

            float mapW = width * tileSize;
            float mapH = height * tileSize;
            float cx = originX + mapW * 0.5f;
            float cz = originZ + mapH * 0.5f;
            float pad = 4.0f;
            float thick = 14.0f;
            float wallH = OuterHorizonRingHeightMeters;
            float centerY = wallH * 0.5f - 6.0f;

            // 4 paredões externos monumentais (46 m) com UVs world-tiled e tangentes reais (sem cubos esticados!)
            CreateTiledWallSlab(ringRoot, "OuterCliff_North",
                new Vector3(cx, centerY, originZ + mapH + pad + thick * 0.5f),
                new Vector3(mapW + pad * 2f + thick * 2f, wallH, thick), wallMat);
            CreateTiledWallSlab(ringRoot, "OuterCliff_South",
                new Vector3(cx, centerY, originZ - pad - thick * 0.5f),
                new Vector3(mapW + pad * 2f + thick * 2f, wallH, thick), wallMat);
            CreateTiledWallSlab(ringRoot, "OuterCliff_West",
                new Vector3(originX - pad - thick * 0.5f, centerY, cz),
                new Vector3(thick, wallH, mapH + pad * 2f + thick * 2f), wallMat);
            CreateTiledWallSlab(ringRoot, "OuterCliff_East",
                new Vector3(originX + mapW + pad + thick * 0.5f, centerY, cz),
                new Vector3(thick, wallH, mapH + pad * 2f + thick * 2f), wallMat);

            // Chão abissal escuro sob 100% do mapa (garante X in [-280..180], Z in [-120..180] no Cenário C)
            CreateTiledWallSlab(ringRoot, "OuterAbyss_FloorMask",
                abyssCenter,
                abyssSize, darkVoidMat);

            HasOuterHorizonRing = true;
        }

        private static void CreateTiledWallSlab(Transform parent, string name, Vector3 pos, Vector3 size, Material mat)
        {
            var go = new GameObject(name);
            go.layer = KharDunEdgeOccluderFader.OccluderLayer;
            go.transform.SetParent(parent, false);
            go.transform.position = pos;

            float hx = size.x * 0.5f;
            float hy = size.y * 0.5f;
            float hz = size.z * 0.5f;
            const float uvScale = 0.16f;

            var verts = new List<Vector3>(24);
            var uvs = new List<Vector2>(24);
            var tris = new List<int>(36);

            // Emite todas as 6 faces com UVs proporcionais ao tamanho em metros (nunca esticado 0..1!)
            AddBoxFace(verts, uvs, tris, new Vector3(-hx, -hy, -hz), new Vector3(-hx, hy, -hz), new Vector3(hx, hy, -hz), new Vector3(hx, -hy, -hz), size.x * uvScale, size.y * uvScale);
            AddBoxFace(verts, uvs, tris, new Vector3(hx, -hy, hz), new Vector3(hx, hy, hz), new Vector3(-hx, hy, hz), new Vector3(-hx, -hy, hz), size.x * uvScale, size.y * uvScale);
            AddBoxFace(verts, uvs, tris, new Vector3(-hx, -hy, hz), new Vector3(-hx, hy, hz), new Vector3(-hx, hy, -hz), new Vector3(-hx, -hy, -hz), size.z * uvScale, size.y * uvScale);
            AddBoxFace(verts, uvs, tris, new Vector3(hx, -hy, -hz), new Vector3(hx, hy, -hz), new Vector3(hx, hy, hz), new Vector3(hx, -hy, hz), size.z * uvScale, size.y * uvScale);
            AddBoxFace(verts, uvs, tris, new Vector3(-hx, hy, -hz), new Vector3(-hx, hy, hz), new Vector3(hx, hy, hz), new Vector3(hx, hy, -hz), size.x * uvScale, size.z * uvScale);
            AddBoxFace(verts, uvs, tris, new Vector3(-hx, -hy, hz), new Vector3(-hx, -hy, -hz), new Vector3(hx, -hy, -hz), new Vector3(hx, -hy, hz), size.x * uvScale, size.z * uvScale);

            var mesh = new Mesh { name = name + "_Mesh" };
            mesh.SetVertices(verts);
            mesh.SetUVs(0, uvs);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateNormals();
            mesh.RecalculateTangents();
            mesh.RecalculateBounds();

            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = mat;
            mr.shadowCastingMode = ShadowCastingMode.Off;
            mr.receiveShadows = true;
        }

        private static void AddBoxFace(List<Vector3> verts, List<Vector2> uvs, List<int> tris,
            Vector3 v0, Vector3 v1, Vector3 v2, Vector3 v3, float uMax, float vMax)
        {
            int i0 = verts.Count;
            verts.Add(v0); verts.Add(v1); verts.Add(v2); verts.Add(v3);
            uvs.Add(new Vector2(0f, 0f)); uvs.Add(new Vector2(0f, vMax));
            uvs.Add(new Vector2(uMax, vMax)); uvs.Add(new Vector2(uMax, 0f));
            tris.Add(i0); tris.Add(i0 + 1); tris.Add(i0 + 2);
            tris.Add(i0); tris.Add(i0 + 2); tris.Add(i0 + 3);
        }

        private static void DarkenLegacyHorizonSkirt(Material darkVoidMat, Vector3 abyssCenter, Vector3 abyssSize, bool isCenarioB)
        {
            if (darkVoidMat == null) return;
            string[] legacyNames = { "KharDun_CenB_AbyssBedrock_Skirt", "KharDun_CenC_DeepBedrock_Skirt" };
            for (int i = 0; i < legacyNames.Length; i++)
            {
                var skirt = GameObject.Find(legacyNames[i]);
                if (skirt == null) continue;
                var mr = skirt.GetComponent<MeshRenderer>();
                if (mr != null) mr.sharedMaterial = darkVoidMat;

                // No Cenário C, o skirt legado parava em X=-162 (antes da Cidadela Final em -187.2); expande para cobrir todo o mundo 180×74.
                if (!isCenarioB && string.Equals(legacyNames[i], "KharDun_CenC_DeepBedrock_Skirt", StringComparison.Ordinal))
                {
                    var tr = skirt.transform;
                    if (Quaternion.Angle(tr.rotation, Quaternion.identity) < 1f)
                    {
                        var mf = skirt.GetComponent<MeshFilter>();
                        if (mf != null && mf.sharedMesh != null)
                        {
                            Vector3 meshSize = mf.sharedMesh.bounds.size;
                            Vector3 meshCenter = mf.sharedMesh.bounds.center;
                            Vector3 pScale = tr.parent != null ? tr.parent.lossyScale : Vector3.one;
                            float absPx = Mathf.Max(1e-4f, Mathf.Abs(pScale.x));
                            float absPz = Mathf.Max(1e-4f, Mathf.Abs(pScale.z));
                            Vector3 scale = tr.localScale;
                            if (meshSize.x > 0.01f)
                                scale.x = Mathf.Max(Mathf.Abs(scale.x), abyssSize.x / (meshSize.x * absPx));
                            if (meshSize.z > 0.01f)
                                scale.z = Mathf.Max(Mathf.Abs(scale.z), abyssSize.z / (meshSize.z * absPz));
                            tr.localScale = scale;

                            Vector3 pos = tr.position;
                            pos.x = abyssCenter.x - meshCenter.x * scale.x * pScale.x;
                            pos.z = abyssCenter.z - meshCenter.z * scale.z * pScale.z;
                            tr.position = pos;
                        }
                    }
                }
            }
        }

        private static void ApplyClosedCavernFogAndCamera(KharDunSceneRuntimeController runtime, bool isCenarioB)
        {
            // Neblina atmosférica profunda com contraste 3-tons (rocha violeta-índigo × névoa esmeralda × tochas âmbar)
            Color deepCavernFog = isCenarioB
                ? new Color(0.056f, 0.068f, 0.140f, 1f)
                : new Color(0.068f, 0.058f, 0.106f, 1f);
            float targetFogDensity = isCenarioB ? 0.0038f : 0.0025f;

            // Recalibra também o KharDunZoneAtmosphere (se existir na cena) para manter leitura cristalina
            // e aplicar SplitToning 3-tons (sombras índigo-violeta + realces esmeralda-dourados)
            var zoneAtmo = FindFirstObjectByType<KharDunZoneAtmosphere>();
            if (zoneAtmo != null && zoneAtmo.Keys != null && zoneAtmo.Keys.Length > 0)
            {
                Color splitShadow = isCenarioB
                    ? new Color(0.24f, 0.22f, 0.44f, 1f)
                    : new Color(0.32f, 0.18f, 0.44f, 1f);
                Color splitHighlight = isCenarioB
                    ? new Color(0.88f, 0.98f, 0.84f, 1f)
                    : new Color(1.00f, 0.88f, 0.72f, 1f);

                for (int i = 0; i < zoneAtmo.Keys.Length; i++)
                {
                    var k = zoneAtmo.Keys[i];
                    k.FogDensity = Mathf.Min(k.FogDensity, targetFogDensity + 0.0008f);
                    k.FogColor = Color.Lerp(k.FogColor, deepCavernFog, 0.65f);
                    k.SunIntensity = Mathf.Max(k.SunIntensity, isCenarioB ? 1.05f : 1.24f);
                    k.SunShadowStrength = Mathf.Min(k.SunShadowStrength, isCenarioB ? 0.68f : 0.56f);
                    k.AmbientSky = new Color(
                        Mathf.Max(k.AmbientSky.r, isCenarioB ? 0.30f : 0.44f),
                        Mathf.Max(k.AmbientSky.g, isCenarioB ? 0.34f : 0.40f),
                        Mathf.Max(k.AmbientSky.b, isCenarioB ? 0.54f : 0.56f),
                        1f);
                    k.AmbientEquator = new Color(
                        Mathf.Max(k.AmbientEquator.r, isCenarioB ? 0.23f : 0.33f),
                        Mathf.Max(k.AmbientEquator.g, isCenarioB ? 0.26f : 0.30f),
                        Mathf.Max(k.AmbientEquator.b, isCenarioB ? 0.40f : 0.44f),
                        1f);
                    k.AmbientGround = new Color(
                        Mathf.Max(k.AmbientGround.r, isCenarioB ? 0.14f : 0.21f),
                        Mathf.Max(k.AmbientGround.g, isCenarioB ? 0.15f : 0.19f),
                        Mathf.Max(k.AmbientGround.b, isCenarioB ? 0.24f : 0.29f),
                        1f);
                    k.Contrast = Mathf.Max(k.Contrast, 6f);
                    k.Saturation = Mathf.Max(k.Saturation, 5f);
                    k.Vignette = Mathf.Max(k.Vignette, 0.16f);
                    k.GradeEnabled = true;
                    k.SplitShadows = splitShadow;
                    k.SplitHighlights = splitHighlight;
                    k.SplitBalance = -6f;
                    // Na expansão 5× do Cenário C, move a chave de clima do Boss para a Cidadela Final (-174m)
                    if (!isCenarioB && !string.IsNullOrEmpty(k.Name)
                        && k.Name.IndexOf("BossMagma", StringComparison.OrdinalIgnoreCase) >= 0)
                    {
                        k.AxisValue = -165f;
                    }
                    zoneAtmo.Keys[i] = k;
                }
                zoneAtmo.SnapToFocus();
            }

            // Calibra o Bloom HDR do KharDunLightingDirector para feixes de luz, tochas e cristais brilharem com suavidade AAA
            var lightDir = FindFirstObjectByType<KharDunLightingDirector>();
            if (lightDir != null && lightDir.Keys != null && lightDir.Keys.Length > 0)
            {
                for (int i = 0; i < lightDir.Keys.Length; i++)
                {
                    var pk = lightDir.Keys[i];
                    // Perfil ENCANTADO: só cristais/tochas/magia (emissivo HDR) passam do limiar — rocha e névoa não brilham.
                    pk.BloomThreshold = EnchantedLookRules.CaveBloomThreshold;
                    pk.BloomIntensity = EnchantedLookRules.CaveBloomIntensity;
                    pk.BloomScatter = EnchantedLookRules.CaveBloomScatter;
                    lightDir.Keys[i] = pk;
                }
            }

            RenderSettings.skybox = null;
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.ExponentialSquared;
            RenderSettings.fogColor = deepCavernFog;
            RenderSettings.fogDensity = targetFogDensity;

            // Luz ambiente Trilight equilibrada com nuance violeta-índigo fria para destacar névoas esmeralda e tochas âmbar
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = isCenarioB
                ? new Color(0.30f, 0.34f, 0.54f)
                : new Color(0.44f, 0.40f, 0.56f);
            RenderSettings.ambientEquatorColor = isCenarioB
                ? new Color(0.23f, 0.26f, 0.40f)
                : new Color(0.33f, 0.30f, 0.44f);
            RenderSettings.ambientGroundColor = isCenarioB
                ? new Color(0.14f, 0.15f, 0.24f)
                : new Color(0.21f, 0.19f, 0.29f);

            Camera cam = runtime.TacticalCamera != null ? runtime.TacticalCamera : Camera.main;
            if (cam != null)
            {
                cam.clearFlags = CameraClearFlags.SolidColor;
                cam.backgroundColor = deepCavernFog;
                var camData = cam.GetComponent<UniversalAdditionalCameraData>();
                if (camData != null)
                {
                    camData.renderPostProcessing = true;
                    camData.requiresDepthTexture = true;
                    camData.requiresColorTexture = true;
                }
            }
        }

        /// <summary>
        /// Desliga apenas os MeshRenderers das paredes legadas quebradas (+1,9 cm de folga, inversões 180° e shader
        /// URP/Lit desalinhado), mantendo Colliders e hierarquia intactos. No Cenário C também desliga todos os
        /// Edge_* da planta 60×44 (incluindo os 17 sobre a costura X=-1,3) e desativa EnvF1_ChaoForaDoGrid.
        /// </summary>
        private static void HideBrokenCenarioBLegacyWallRenderers(bool isCenarioB, Transform selfRoot = null)
        {
            var allTransforms = FindObjectsByType<Transform>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            for (int i = 0; i < allTransforms.Length; i++)
            {
                var tr = allTransforms[i];
                if (tr == null || (selfRoot != null && tr.IsChildOf(selfRoot))) continue;
                string objName = tr.name;
                if (string.IsNullOrEmpty(objName)) continue;

                if (isCenarioB)
                {
                    bool isLegacyCavBWall = objName.StartsWith("CavB_CavernWall_Lv", StringComparison.Ordinal);
                    bool isLegacyBordasWall = false;
                    if (!isLegacyCavBWall && objName.StartsWith("Edge_cave_wall_straight_01", StringComparison.Ordinal))
                    {
                        isLegacyBordasWall = HasAncestorNamed(tr, "EnvF1_Bordas");
                    }

                    if (!isLegacyCavBWall && !isLegacyBordasWall) continue;

                    var mrs = tr.GetComponentsInChildren<MeshRenderer>(true);
                    for (int m = 0; m < mrs.Length; m++)
                    {
                        if (mrs[m] != null) mrs[m].enabled = false;
                    }
                }
                else
                {
                    bool isOuterGround = string.Equals(objName, "EnvF1_ChaoForaDoGrid", StringComparison.Ordinal);
                    bool isLegacyBordasRoot = string.Equals(objName, "EnvF1_Bordas", StringComparison.Ordinal);
                    bool isLegacyEdgeWall = objName.StartsWith("Edge_cave_wall_", StringComparison.Ordinal)
                                            || objName.StartsWith("Edge_prop_", StringComparison.Ordinal)
                                            || (objName.StartsWith("Edge_", StringComparison.Ordinal) && HasAncestorNamed(tr, "EnvF1_Bordas"));

                    if (!isOuterGround && !isLegacyBordasRoot && !isLegacyEdgeWall) continue;

                    var mrs = tr.GetComponentsInChildren<MeshRenderer>(true);
                    for (int m = 0; m < mrs.Length; m++)
                    {
                        if (mrs[m] != null) mrs[m].enabled = false;
                    }

                    if (isOuterGround)
                        tr.gameObject.SetActive(false);
                }
            }
        }

        private static bool HasAncestorNamed(Transform tr, string ancestorName)
        {
            if (tr == null) return false;
            var p = tr.parent;
            while (p != null)
            {
                if (string.Equals(p.name, ancestorName, StringComparison.Ordinal))
                    return true;
                p = p.parent;
            }
            return false;
        }

        private static bool IsDeadCenarioCLegacyEdgeRenderer(Renderer r, bool isCenarioB)
        {
            if (isCenarioB || r == null) return false;
            var tr = r.transform;
            while (tr != null)
            {
                string n = tr.name;
                if (!string.IsNullOrEmpty(n)
                    && (string.Equals(n, "EnvF1_Bordas", StringComparison.Ordinal)
                        || n.StartsWith("Edge_", StringComparison.Ordinal)))
                {
                    return true;
                }
                tr = tr.parent;
            }
            return false;
        }

        private static bool IsCavernWallOrCliffRenderer(Renderer r)
        {
            if (r == null) return false;
            var tr = r.transform;
            while (tr != null)
            {
                string n = tr.name;
                if (!string.IsNullOrEmpty(n)
                    && (n.StartsWith("CavernWallChunk", StringComparison.Ordinal)
                        || n.StartsWith("ObsidianCliff", StringComparison.Ordinal)))
                {
                    return true;
                }
                tr = tr.parent;
            }
            return false;
        }

        private void RegisterWithOccluderFader(List<Renderer> newRenderers, bool isCenarioB)
        {
            if (newRenderers == null || newRenderers.Count == 0) return;
            var fader = FindFirstObjectByType<KharDunEdgeOccluderFader>();
            if (fader == null)
            {
                fader = gameObject.AddComponent<KharDunEdgeOccluderFader>();
                fader.CastRadius = 0.38f;
                fader.IntervalSeconds = 0.06f;
                fader.HeroAimHeight = 1.25f;
            }
            else
            {
                fader.CastRadius = Mathf.Min(fader.CastRadius, 0.40f);
                fader.IntervalSeconds = Mathf.Min(fader.IntervalSeconds, 0.06f);
            }

            int existingCount = fader.EdgeRenderers != null ? fader.EdgeRenderers.Length : 0;
            var merged = new List<Renderer>(newRenderers.Count + existingCount);
            var seen = new HashSet<Renderer>();
            if (fader.EdgeRenderers != null)
            {
                for (int i = 0; i < fader.EdgeRenderers.Length; i++)
                {
                    var r = fader.EdgeRenderers[i];
                    if (r != null && r.enabled && r.gameObject.activeInHierarchy && !IsDeadCenarioCLegacyEdgeRenderer(r, isCenarioB) && seen.Add(r))
                        merged.Add(r);
                }
            }
            for (int i = 0; i < newRenderers.Count; i++)
            {
                var r = newRenderers[i];
                if (r != null && r.enabled && r.gameObject.activeInHierarchy && seen.Add(r))
                    merged.Add(r);
            }

            // Evita corrida de ocultamento permanente: restaura qualquer chunk/rocha preso em ShadowsOnly antes de RebuildCache().
            for (int i = 0; i < merged.Count; i++)
            {
                var r = merged[i];
                if (r != null && r.gameObject.activeInHierarchy
                    && r.shadowCastingMode == ShadowCastingMode.ShadowsOnly
                    && IsCavernWallOrCliffRenderer(r))
                {
                    r.shadowCastingMode = ShadowCastingMode.On;
                }
            }

            fader.EdgeRenderers = merged.ToArray();
            fader.RebuildCache();
        }

        private static Material CreateCavernCliffMaterial(bool isCenarioB)
        {
            Shader sh = Resources.Load<Shader>("Shaders/Environment/PD_KharDunCavernWallAAA")
                        ?? Shader.Find("PlanetDiscover/KharDun/CavernWallAAA")
                        ?? Shader.Find("Universal Render Pipeline/Lit")
                        ?? Shader.Find("Standard");
            var mat = new Material(sh) { name = isCenarioB ? "Mat_CavernHighCliff_B" : "Mat_CavernHighCliff_C" };
            mat.enableInstancing = true;

            // Usa a textura SEAMLESS tileable de estratos rochosos esculpidos + normal + veios minerais!
            var albedo = Resources.Load<Texture2D>(WallStrataAlbedoResource)
                         ?? Resources.Load<Texture2D>("Textures/KharDun/cave_wall_straight_01_albedo");
            var normal = Resources.Load<Texture2D>(WallStrataNormalResource)
                         ?? Resources.Load<Texture2D>("Textures/KharDun/cave_wall_straight_01_normal");
            var emissive = Resources.Load<Texture2D>(WallStrataEmissiveResource);

            if (albedo != null)
            {
                if (mat.HasProperty("_BaseMap")) mat.SetTexture("_BaseMap", albedo);
                if (mat.HasProperty("_MainTex")) mat.SetTexture("_MainTex", albedo);
            }
            if (normal != null && mat.HasProperty("_BumpMap"))
            {
                mat.SetTexture("_BumpMap", normal);
                if (mat.HasProperty("_BumpScale")) mat.SetFloat("_BumpScale", 1.65f);
                mat.EnableKeyword("_NORMALMAP");
            }

            // Tom rochoso mineral com leitura limpa + parâmetros triplanares/AO de contato do shader CavernWallAAA
            Color tint = isCenarioB
                ? new Color(0.86f, 0.90f, 1.00f, 1f)
                : new Color(0.94f, 0.90f, 1.00f, 1f);
            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", tint);
            if (mat.HasProperty("_Color")) mat.SetColor("_Color", tint);
            if (mat.HasProperty("_Smoothness")) mat.SetFloat("_Smoothness", 0.28f);
            if (mat.HasProperty("_Metallic")) mat.SetFloat("_Metallic", 0.08f);
            if (mat.HasProperty("_TriplanarScale")) mat.SetFloat("_TriplanarScale", 0.20f);
            if (mat.HasProperty("_AmbientFloorColor"))
            {
                mat.SetColor("_AmbientFloorColor", isCenarioB
                    ? new Color(0.14f, 0.20f, 0.28f, 1f)
                    : new Color(0.15f, 0.15f, 0.24f, 1f));
            }
            if (mat.HasProperty("_FloorAOBaseY")) mat.SetFloat("_FloorAOBaseY", isCenarioB ? 0.45f : 0.85f);
            if (mat.HasProperty("_FloorAOHeight")) mat.SetFloat("_FloorAOHeight", 1.95f);
            if (mat.HasProperty("_FloorAOStrength")) mat.SetFloat("_FloorAOStrength", 0.52f);
            if (mat.HasProperty("_TopRimColor"))
            {
                mat.SetColor("_TopRimColor", isCenarioB
                    ? new Color(0.04f, 0.07f, 0.12f, 1f)
                    : new Color(0.05f, 0.04f, 0.10f, 1f));
            }

            // Brilho sutil nos micro-veios cristalinos da rocha para leitura AAA na caverna
            if (emissive != null && mat.HasProperty("_EmissionColor"))
            {
                mat.EnableKeyword("_EMISSION");
                mat.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
                if (mat.HasProperty("_EmissionMap")) mat.SetTexture("_EmissionMap", emissive);
                Color emTint = isCenarioB
                    ? new Color(0.30f, 0.56f, 0.78f, 1f)
                    : new Color(0.48f, 0.30f, 0.68f, 1f);
                mat.SetColor("_EmissionColor", emTint);
            }
            return mat;
        }

        /// <summary>
        /// Material das formacoes de rocha: MESMOS estratos/normal/emissiva (e tint) dos paredoes, para casar com a pedra
        /// azul em volta. O material antigo (albedo obsidiana ~2,8x mais escuro + emissiva HDR (0,6;1,75;2,05) sobre manchas
        /// brancas) saia preto chapado com um risco ciano/branco estourado no meio da caverna.
        /// </summary>
        private static Material CreateCavernRockAccentMaterial(bool isCenarioB)
        {
            var mat = CreateCavernCliffMaterial(isCenarioB);
            mat.name = isCenarioB ? "Mat_CavernRockAccent_B" : "Mat_CavernRockAccent_C";
            // Basalto vulcânico escuro e especular sobre os mesmos estratos triplanares (quebra silhueta sem risco neon estourado).
            Color basaltTint = isCenarioB
                ? new Color(0.46f, 0.50f, 0.60f, 1f)
                : new Color(0.48f, 0.44f, 0.56f, 1f);
            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", basaltTint);
            if (mat.HasProperty("_Color")) mat.SetColor("_Color", basaltTint);
            if (mat.HasProperty("_Smoothness")) mat.SetFloat("_Smoothness", 0.52f);
            if (mat.HasProperty("_Metallic")) mat.SetFloat("_Metallic", 0.16f);
            if (mat.HasProperty("_AmbientFloorColor"))
            {
                mat.SetColor("_AmbientFloorColor", isCenarioB
                    ? new Color(0.09f, 0.12f, 0.18f, 1f)
                    : new Color(0.10f, 0.09f, 0.15f, 1f));
            }
            if (mat.HasProperty("_EmissionColor"))
            {
                mat.SetColor("_EmissionColor", isCenarioB
                    ? new Color(0.18f, 0.34f, 0.50f, 1f)
                    : new Color(0.28f, 0.18f, 0.44f, 1f));
            }
            return mat;
        }

        private static Material CreateAbyssVoidMaterial(bool isCenarioB)
        {
            Shader sh = Shader.Find("Universal Render Pipeline/Unlit")
                        ?? Shader.Find("Universal Render Pipeline/Lit")
                        ?? Shader.Find("Standard");
            var mat = new Material(sh) { name = "Mat_CavernAbyssVoid" };
            Color col = isCenarioB
                ? new Color(0.022f, 0.032f, 0.056f, 1f)
                : new Color(0.045f, 0.042f, 0.068f, 1f);
            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", col);
            if (mat.HasProperty("_Color")) mat.SetColor("_Color", col);
            if (mat.HasProperty("_Smoothness")) mat.SetFloat("_Smoothness", 0.02f);
            return mat;
        }
    }
}
