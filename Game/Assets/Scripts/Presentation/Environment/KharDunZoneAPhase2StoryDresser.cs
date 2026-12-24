using System;
using System.Collections.Generic;
using PlanetDiscover.Core.Story;
using UnityEngine;
using UnityEngine.Rendering;

namespace PlanetDiscover.Presentation
{
    public enum ZoneADecalKind
    {
        ImpactCraterGroove = 0,
        ScorchBurn = 1,
        DragTrail = 2,
        FootprintTrail = 3,
        OilStain = 4,
        GroundCrack = 5
    }

    public readonly struct ZoneADecalSpec
    {
        public readonly ZoneADecalKind Kind;
        public readonly Vector3 Position;
        public readonly float YawDegrees;
        public readonly Vector3 Size; // width, height (length on ground), projection depth
        public readonly float Opacity;

        public ZoneADecalSpec(ZoneADecalKind kind, Vector3 position, float yawDegrees, Vector3 size, float opacity)
        {
            Kind = kind;
            Position = position;
            YawDegrees = yawDegrees;
            Size = size;
            Opacity = opacity;
        }
    }

    public readonly struct ZoneAPropPlacementSpec
    {
        public readonly string ResourcePath;
        public readonly string AssetKey;
        public readonly int ClusterId;
        public readonly Vector3 Position;
        public readonly float YawDegrees;
        public readonly float Scale;
        public readonly float TiltX;
        public readonly float TiltZ;

        public ZoneAPropPlacementSpec(
            string resourcePath,
            string assetKey,
            int clusterId,
            Vector3 position,
            float yawDegrees,
            float scale,
            float tiltX,
            float tiltZ)
        {
            ResourcePath = resourcePath;
            AssetKey = assetKey;
            ClusterId = clusterId;
            Position = position;
            YawDegrees = yawDegrees;
            Scale = scale;
            TiltX = tiltX;
            TiltZ = tiltZ;
        }
    }

    public sealed class ZoneAPhase2LayoutPlan
    {
        public readonly List<ZoneADecalSpec> Decals = new List<ZoneADecalSpec>();
        public readonly List<ZoneAPropPlacementSpec> ScatteredProps = new List<ZoneAPropPlacementSpec>();
        public readonly List<int> ClusterSizes = new List<int>();
        public Vector2 ShipXZ;
        public Vector2 CampXZ;
        public Vector2 CaveXZ;
    }

    /// <summary>
    /// FASE 2 — Cenário e História de Khar-Dûn (Cenário A · Cratera da Nave → Entrada da Caverna):
    /// 7. Decals URP (DecalProjector): sulco de impacto e queimado da nave, rastro de arrasto até o acampamento,
    ///    pegadas, manchas de óleo e rachaduras (usando as texturas reais em Resources/Textures/Environment/ZoneA/Decals).
    /// 8. Espalhamento regrado de 350–500 props em clusters de 3–7 peças, denso nas laterais e limpo no eixo da trilha,
    ///    escala de 0,7 a 2,5× com inclinação orgânica; `prop_stalagmite_a` restrito exclusivamente à vizinhança da caverna.
    /// 9. 4 Vinhetas narrativas sequenciais (destroços da nave → acampamento → trilha de ossos → entrada da caverna)
    ///    + flipbooks VFX 4×4 (fumaça, brasas, faíscas elétricas, poeira do deserto, cristais e feixe godray).
    /// </summary>
    public sealed partial class KharDunZoneAPhase2StoryDresser : MonoBehaviour
    {
        public const string RootObjectName = "ZoneA_Phase2_StoryAndDecals";
        public const float CaveStalagmiteMaxRadiusMeters = 36f;
        public const float ShipCrystalExclusionRadiusMeters = 28f;
        public const float TrailAxisClearHalfWidthMeters = 3.6f;

        private const int Seed = 20261208;

        public ZoneAPhase2LayoutPlan ActivePlan { get; private set; }
        private readonly Dictionary<string, GameObject> _prefabCache = new Dictionary<string, GameObject>(StringComparer.Ordinal);
        private Material _fallbackLitMat;

        public static KharDunZoneAPhase2StoryDresser EnsureInScene(Transform parent, KharDunCenarioAGridData grid)
        {
            var existing = FindFirstObjectByType<KharDunZoneAPhase2StoryDresser>();
            if (existing != null)
            {
                if (existing.ActivePlan == null)
                    existing.BuildAll(grid ?? KharDunCenarioAGridData.Build());
                return existing;
            }

            var go = new GameObject(RootObjectName);
            if (parent != null) go.transform.SetParent(parent, false);
            var dresser = go.AddComponent<KharDunZoneAPhase2StoryDresser>();
            dresser.BuildAll(grid ?? KharDunCenarioAGridData.Build());
            return dresser;
        }

        public static ZoneAPhase2LayoutPlan BuildDeterministicPlan(KharDunCenarioAGridData grid)
        {
            grid ??= KharDunCenarioAGridData.Build();
            var hf = KharDunZoneAHeightField.GetOrCreateShared(grid);
            var plan = new ZoneAPhase2LayoutPlan
            {
                ShipXZ = hf.ShipXZ,
                CampXZ = FindSocketXZ(grid, "Socket_Camp_Hearth", new Vector2(24.0f, 50.0f)),
                CaveXZ = hf.CaveXZ
            };

            PlanAllDecals(grid, hf, plan);
            PlanClusteredProps(grid, hf, plan);
            return plan;
        }

        public void BuildAll(KharDunCenarioAGridData grid)
        {
            grid ??= KharDunCenarioAGridData.Build();
            ActivePlan = BuildDeterministicPlan(grid);

            _fallbackLitMat = Resources.Load<Material>("HD2D_PBRNormalTemplate")
                           ?? Resources.Load<Material>("HD2D_LitTemplate");
            if (_fallbackLitMat == null)
            {
                var sh = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
                if (sh != null) _fallbackLitMat = new Material(sh);
            }

            ApplySmoothTerrainTextureBlend();
            InstantiateAllDecals(grid, ActivePlan);
            BuildInstancedClusteredProps(ActivePlan);
            InstantiateFlipbookVfx(grid, ActivePlan);
            ApplyZoneADuskSkyboxIfAvailable();
        }

        private void OnEnable()
        {
            RenderPipelineManager.beginCameraRendering -= OnBeginCameraRendering;
            RenderPipelineManager.beginCameraRendering += OnBeginCameraRendering;
        }

        private void OnDisable()
        {
            RenderPipelineManager.beginCameraRendering -= OnBeginCameraRendering;
        }

        private void OnDestroy()
        {
            RenderPipelineManager.beginCameraRendering -= OnBeginCameraRendering;
            for (int i = 0; i < _ownedDecalMeshes.Count; i++) SafeDestroy(_ownedDecalMeshes[i]);
            _ownedDecalMeshes.Clear();
            foreach (var kv in _decalMaterials) SafeDestroy(kv.Value);
            _decalMaterials.Clear();
            for (int i = 0; i < _ownedVfxMaterials.Count; i++) SafeDestroy(_ownedVfxMaterials[i]);
            _ownedVfxMaterials.Clear();
            for (int i = 0; i < _ownedPropMaterials.Count; i++) SafeDestroy(_ownedPropMaterials[i]);
            _ownedPropMaterials.Clear();
            _propMaterialCache.Clear();
            _propBatches.Clear();
            ClearInstancedPropColliders();
        }

        private void OnBeginCameraRendering(ScriptableRenderContext ctx, Camera cam)
        {
            if (cam == null || !isActiveAndEnabled) return;
            if (cam.cameraType == CameraType.Preview || cam.cameraType == CameraType.Reflection) return;
            if (gameObject.scene.IsValid() && cam.scene.IsValid() && cam.scene != gameObject.scene) return;
            DrawInstancedProps(cam);
        }

        private void ApplyZoneADuskSkyboxIfAvailable()
        {
            var skyTex = Resources.Load<Texture2D>("Textures/Environment/ZoneA/skybox_khardun_dusk_moons");
            if (skyTex == null) return;
            var panoShader = Shader.Find("Skybox/Panoramic");
            if (panoShader == null) return;
            var mat = new Material(panoShader);
            mat.SetTexture("_MainTex", skyTex);
            mat.SetFloat("_Exposure", 0.92f);
            // AAA Fase 1: o sol pintado no panorama (u ≈ 0,36) alinhado ao azimute da luz direcional da Zona A
            // (euler 27/135 → sol vindo de atan2(z,x) = 135°, u0 = 0,125): rotação = (0,125 − 0,36)·360 ≈ −85° → 275°.
            mat.SetFloat("_Rotation", 275f);
            RenderSettings.skybox = mat;
        }

        private GameObject LoadCachedModel(string resourcePath)
        {
            if (string.IsNullOrEmpty(resourcePath)) return null;
            if (_prefabCache.TryGetValue(resourcePath, out var cached)) return cached;
            var loaded = Resources.Load<GameObject>(resourcePath);
            _prefabCache[resourcePath] = loaded;
            return loaded;
        }

        private static Vector2 FindSocketXZ(KharDunCenarioAGridData grid, string socketName, Vector2 fallback)
        {
            if (grid?.Sockets != null)
            {
                for (int i = 0; i < grid.Sockets.Count; i++)
                {
                    var s = grid.Sockets[i];
                    if (string.Equals(s.Name, socketName, StringComparison.Ordinal))
                        return new Vector2(KharDunCenarioAGridData.GridToWorldX(s.GridX), KharDunCenarioAGridData.GridToWorldZ(s.GridY));
                }
            }
            return fallback;
        }

        private static bool IsNearAnySocket(KharDunCenarioAGridData grid, float x, float z, float minDist)
        {
            if (grid?.Sockets == null) return false;
            float minSq = minDist * minDist;
            for (int i = 0; i < grid.Sockets.Count; i++)
            {
                var s = grid.Sockets[i];
                float sx = KharDunCenarioAGridData.GridToWorldX(s.GridX);
                float sz = KharDunCenarioAGridData.GridToWorldZ(s.GridY);
                float dx = x - sx, dz = z - sz;
                if (dx * dx + dz * dz < minSq) return true;
            }
            return false;
        }

        private static bool IsNearAnyArenaCenter(KharDunCenarioAGridData grid, float x, float z, float padMeters)
        {
            if (grid?.Arenas == null) return false;
            for (int i = 0; i < grid.Arenas.Count; i++)
            {
                var a = grid.Arenas[i];
                float x0 = KharDunCenarioAGridData.GridToWorldX(a.MinX) - padMeters;
                float x1 = KharDunCenarioAGridData.GridToWorldX(a.MaxX) + padMeters;
                float zMin = KharDunCenarioAGridData.GridToWorldZ(a.MaxY) - padMeters;
                float zMax = KharDunCenarioAGridData.GridToWorldZ(a.MinY) + padMeters;
                if (x >= x0 && x <= x1 && z >= zMin && z <= zMax) return true;
            }
            return false;
        }

        private static void SafeDestroy(UnityEngine.Object obj)
        {
            if (obj == null) return;
            if (Application.isPlaying) Destroy(obj);
            else DestroyImmediate(obj);
        }
    }
}
