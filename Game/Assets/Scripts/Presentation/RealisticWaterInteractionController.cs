using System.Collections.Generic;
using UnityEngine;

namespace PlanetDiscover.Presentation
{
    /// <summary>
    /// F14 — Controlador de Água Realista Translúcida + Pedras Submersas + Ondulações (Wake & Ripples):
    /// Inspirado no Print 8:
    /// - Superfície translúcida URP HLSL que revela pedras submersas no leito e bordas rochosas;
    /// - Ao o herói (ou aliados/monstros) caminhar dentro da água, envia ondas em tempo real para o shader
    ///   (_Ripple0.._Ripple3) e spawna anéis 3D de wake + respingos d'água seguindo cada passo!
    /// - Aplica resistência realista leve na água (0.86x velocidade) sem travar a movimentação.
    /// </summary>
    public sealed class RealisticWaterInteractionController : MonoBehaviour
    {
        public sealed class WaterZone
        {
            public string ZoneId;
            public Vector3 CenterWorld;
            public float SurfaceY;
            public bool IsBox;
            public float HalfSizeX;
            public float HalfSizeZ;
            public float Radius;
            public Material WaterMaterial;
        }

        private sealed class WakeRingVfx
        {
            public GameObject Root;
            public Material Mat;
            public float Age;
            public float Duration;
            public float StartScale;
            public float EndScale;
        }

        private struct RippleSlot
        {
            public Vector3 WorldPos;
            public float Age;
            public bool Active;
        }

        private static readonly int PropRipple0 = RealisticWaterSurfaceLibrary.PropRipple0;
        private static readonly int PropRipple1 = RealisticWaterSurfaceLibrary.PropRipple1;
        private static readonly int PropRipple2 = RealisticWaterSurfaceLibrary.PropRipple2;
        private static readonly int PropRipple3 = RealisticWaterSurfaceLibrary.PropRipple3;

        private readonly List<WaterZone> _zones = new List<WaterZone>();
        private readonly List<WakeRingVfx> _activeWakes = new List<WakeRingVfx>();
        private readonly RippleSlot[] _ripples = new RippleSlot[4];
        private int _nextRippleSlot;

        private RealisticWaterPreset _activePreset = RealisticWaterPreset.RiverCrystalBlue;
        private Material _sharedWaterMaterial;
        private Material _submergedStoneMat;
        private Material _shoreStoneMat;
        private Material _riverbedMat;
        private Transform _vfxRoot;
        private Vector3 _lastHeroSamplePos;
        private bool _hasLastHeroPos;
        private float _stepWakeCooldown;

        public int RegisteredWaterZoneCount => _zones.Count;
        public int ActiveWakeRippleCount => _activeWakes.Count;
        public bool IsHeroInWater { get; private set; }
        public float WaterMovementSpeedMultiplier => IsHeroInWater ? 0.86f : 1.0f;
        public Material SharedWaterMaterial => _sharedWaterMaterial;
        public RealisticWaterPreset ActivePreset => _activePreset;

        /// <summary>
        /// Altera exclusivamente a paleta de cores da água deste cenário mantendo 100% da mesma física global.
        /// </summary>
        public void SetColorPreset(RealisticWaterPreset preset)
        {
            _activePreset = preset;
            if (_sharedWaterMaterial != null)
                RealisticWaterSurfaceLibrary.ApplyColorPalette(_sharedWaterMaterial, preset);
        }

        public void ResetZones()
        {
            _zones.Clear();
            IsHeroInWater = false;
            _hasLastHeroPos = false;
            for (int i = 0; i < _ripples.Length; i++)
                _ripples[i] = new RippleSlot { WorldPos = new Vector3(0f, -999f, 0f), Age = 10f, Active = false };
            ClearActiveWakes();
        }

        public GameObject BuildRealisticWaterPool(
            Transform parentRoot,
            string zoneId,
            Vector3 centerWorld,
            float surfaceY,
            bool isBox,
            float halfSizeX,
            float halfSizeZ,
            float radius,
            List<GameObject> trackIntoList = null)
        {
            EnsureMaterials();

            var poolRoot = new GameObject($"RealisticWater_{zoneId}");
            poolRoot.transform.SetParent(parentRoot, false);
            poolRoot.transform.position = Vector3.zero;
            trackIntoList?.Add(poolRoot);

            float sx = isBox ? Mathf.Max(1.5f, halfSizeX * 2f) : Mathf.Max(2.0f, radius * 2f);
            float sz = isBox ? Mathf.Max(1.5f, halfSizeZ * 2f) : Mathf.Max(2.0f, radius * 2f);

            // 1. Leito submerso escuro (abaixo da superfície translúcida)
            var bed = GameObject.CreatePrimitive(isBox ? PrimitiveType.Cube : PrimitiveType.Cylinder);
            SafeDestroy(bed.GetComponent<Collider>());
            bed.name = "Riverbed";
            bed.transform.SetParent(poolRoot.transform, false);
            bed.transform.position = new Vector3(centerWorld.x, surfaceY - 0.24f, centerWorld.z);
            bed.transform.localScale = isBox
                ? new Vector3(sx * 1.02f, 0.08f, sz * 1.02f)
                : new Vector3(sx * 1.02f, 0.04f, sz * 1.02f);
            bed.GetComponent<MeshRenderer>().sharedMaterial = _riverbedMat;

            // 2. Pedras submersas visíveis através da água translúcida + pedras de margem (Print 8!)
            var rng = new System.Random(zoneId != null ? zoneId.GetHashCode() : 881);
            int submergedStoneCount = Mathf.Clamp(Mathf.RoundToInt(sx * sz * 0.35f), 6, 18);
            for (int i = 0; i < submergedStoneCount; i++)
            {
                float rx, rz;
                if (isBox)
                {
                    rx = ((float)rng.NextDouble() * 2f - 1f) * (halfSizeX * 0.84f);
                    rz = ((float)rng.NextDouble() * 2f - 1f) * (halfSizeZ * 0.84f);
                }
                else
                {
                    float ang = (float)(rng.NextDouble() * Mathf.PI * 2.0);
                    float dist = Mathf.Sqrt((float)rng.NextDouble()) * (radius * 0.84f);
                    rx = Mathf.Cos(ang) * dist;
                    rz = Mathf.Sin(ang) * dist;
                }

                bool isLargeBoulder = (i % 5 == 0);
                var stone = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                SafeDestroy(stone.GetComponent<Collider>());
                stone.name = isLargeBoulder ? $"WaterBoulder_{i}" : $"SubmergedStone_{i}";
                stone.transform.SetParent(poolRoot.transform, false);
                float stScale = isLargeBoulder
                    ? 0.55f + (float)rng.NextDouble() * 0.45f
                    : 0.22f + (float)rng.NextDouble() * 0.28f;
                stone.transform.position = new Vector3(
                    centerWorld.x + rx,
                    isLargeBoulder ? surfaceY - 0.04f : surfaceY - 0.19f,
                    centerWorld.z + rz);
                stone.transform.rotation = Quaternion.Euler(
                    (float)rng.NextDouble() * 25f,
                    (float)rng.NextDouble() * 360f,
                    (float)rng.NextDouble() * 25f);
                stone.transform.localScale = new Vector3(stScale * 1.25f, stScale * 0.62f, stScale * 1.1f);
                stone.GetComponent<MeshRenderer>().sharedMaterial = isLargeBoulder ? _shoreStoneMat : _submergedStoneMat;
            }

            // 3. Anel de pedrinhas na margem do riacho (dá acabamento fotográfico como no Print 8)
            int rimRocks = Mathf.Clamp(Mathf.RoundToInt((sx + sz) * 1.4f), 14, 32);
            for (int i = 0; i < rimRocks; i++)
            {
                float t = i / (float)rimRocks;
                Vector3 edgePos;
                if (isBox)
                {
                    float perim = t * 4f;
                    if (perim < 1f) edgePos = new Vector3(Mathf.Lerp(-halfSizeX, halfSizeX, perim), surfaceY - 0.03f, -halfSizeZ);
                    else if (perim < 2f) edgePos = new Vector3(halfSizeX, surfaceY - 0.03f, Mathf.Lerp(-halfSizeZ, halfSizeZ, perim - 1f));
                    else if (perim < 3f) edgePos = new Vector3(Mathf.Lerp(halfSizeX, -halfSizeX, perim - 2f), surfaceY - 0.03f, halfSizeZ);
                    else edgePos = new Vector3(-halfSizeX, surfaceY - 0.03f, Mathf.Lerp(halfSizeZ, -halfSizeZ, perim - 3f));
                }
                else
                {
                    float a = t * Mathf.PI * 2f;
                    edgePos = new Vector3(Mathf.Cos(a) * radius, surfaceY - 0.03f, Mathf.Sin(a) * radius);
                }

                var rimStone = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                SafeDestroy(rimStone.GetComponent<Collider>());
                rimStone.name = $"ShoreStone_{i}";
                rimStone.transform.SetParent(poolRoot.transform, false);
                rimStone.transform.position = new Vector3(centerWorld.x + edgePos.x, edgePos.y, centerWorld.z + edgePos.z);
                float rSc = 0.24f + (float)rng.NextDouble() * 0.26f;
                rimStone.transform.localScale = new Vector3(rSc * 1.3f, rSc * 0.65f, rSc * 1.15f);
                rimStone.GetComponent<MeshRenderer>().sharedMaterial = _shoreStoneMat;
            }

            // 4. Superfície de Água Realista Física Padronizada (malha subdividida 3D com ondas de Gerstner, refração, cáusticas e ripples!)
            var surface = new GameObject($"WaterSurface_{zoneId}");
            surface.transform.SetParent(poolRoot.transform, false);
            surface.transform.position = new Vector3(centerWorld.x, surfaceY, centerWorld.z);
            surface.transform.rotation = Quaternion.identity;
            surface.transform.localScale = Vector3.one;
            surface.layer = 4; // Water
            Mesh waterMesh = isBox
                ? RealisticWaterSurfaceLibrary.CreateSubdividedWaterMesh(
                    $"PD_WaterPoolGrid_{zoneId}",
                    sx,
                    sz,
                    Mathf.Clamp(Mathf.RoundToInt(sx * 2.5f), 10, 40),
                    Mathf.Clamp(Mathf.RoundToInt(sz * 2.5f), 10, 40))
                : RealisticWaterSurfaceLibrary.CreateSubdividedDiscMesh(
                    $"PD_WaterPoolDisc_{zoneId}",
                    Mathf.Max(1.0f, radius),
                    Mathf.Clamp(Mathf.RoundToInt(radius * 2f), 8, 24),
                    40);
            surface.AddComponent<MeshFilter>().sharedMesh = waterMesh;
            var surfaceRenderer = surface.AddComponent<MeshRenderer>();
            surfaceRenderer.sharedMaterial = _sharedWaterMaterial;
            surfaceRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            surfaceRenderer.receiveShadows = true;

            _zones.Add(new WaterZone
            {
                ZoneId = zoneId,
                CenterWorld = centerWorld,
                SurfaceY = surfaceY,
                IsBox = isBox,
                HalfSizeX = halfSizeX,
                HalfSizeZ = halfSizeZ,
                Radius = radius,
                WaterMaterial = _sharedWaterMaterial
            });

            return poolRoot;
        }

        public bool IsPositionInWater(Vector3 worldPos, out float waterSurfaceY)
        {
            for (int i = 0; i < _zones.Count; i++)
            {
                var z = _zones[i];
                if (z.IsBox)
                {
                    if (Mathf.Abs(worldPos.x - z.CenterWorld.x) <= z.HalfSizeX &&
                        Mathf.Abs(worldPos.z - z.CenterWorld.z) <= z.HalfSizeZ)
                    {
                        waterSurfaceY = z.SurfaceY;
                        return true;
                    }
                }
                else
                {
                    float dx = worldPos.x - z.CenterWorld.x;
                    float dz = worldPos.z - z.CenterWorld.z;
                    if (dx * dx + dz * dz <= z.Radius * z.Radius)
                    {
                        waterSurfaceY = z.SurfaceY;
                        return true;
                    }
                }
            }

            waterSurfaceY = 0f;
            return false;
        }

        public void TickWaterInteraction(Vector3 heroWorldPos, float dt)
        {
            if (dt < 0f) dt = 0f;

            // Atualiza idade das ondas no shader
            for (int i = 0; i < _ripples.Length; i++)
            {
                if (_ripples[i].Active)
                {
                    _ripples[i].Age += dt;
                    if (_ripples[i].Age > 2.3f)
                        _ripples[i].Active = false;
                }
            }

            bool inWater = IsPositionInWater(heroWorldPos, out float surfY);
            IsHeroInWater = inWater;

            if (inWater)
            {
                float movedDist = _hasLastHeroPos
                    ? Vector2.Distance(new Vector2(heroWorldPos.x, heroWorldPos.z), new Vector2(_lastHeroSamplePos.x, _lastHeroSamplePos.z))
                    : 0.45f;

                _stepWakeCooldown -= dt;
                if (movedDist >= 0.28f || _stepWakeCooldown <= 0f)
                {
                    EmitWaterWakeRipple(new Vector3(heroWorldPos.x, surfY + 0.025f, heroWorldPos.z), movedDist >= 0.28f ? 1.0f : 0.55f);
                    _stepWakeCooldown = movedDist >= 0.28f ? 0.20f : 0.78f;
                }
            }

            _lastHeroSamplePos = heroWorldPos;
            _hasLastHeroPos = true;

            PushRipplesToShader();
            UpdateWakeRings(dt);
        }

        public void EmitWaterWakeRipple(Vector3 worldSurfacePos, float intensity = 1.0f)
        {
            // 1. Registra onda no shader de superfície
            _ripples[_nextRippleSlot] = new RippleSlot
            {
                WorldPos = worldSurfacePos,
                Age = 0f,
                Active = true
            };
            _nextRippleSlot = (_nextRippleSlot + 1) % _ripples.Length;
            PushRipplesToShader();

            // 2. Spawna anel 3D translúcido de espuma/wake na superfície (visível de qualquer ângulo!)
            if (_vfxRoot == null)
            {
                var go = new GameObject("RealisticWater_WakeVfxRoot");
                go.transform.SetParent(transform, false);
                _vfxRoot = go.transform;
            }

            Shader wakeShader = Shader.Find("Sprites/Default")
                ?? Shader.Find("Universal Render Pipeline/Unlit")
                ?? Shader.Find("Unlit/Color");
            var wakeMat = new Material(wakeShader);
            var ringTex = Resources.Load<Texture2D>("Textures/VFX/vfx_07b_shockwave_ring");
            if (ringTex != null) wakeMat.mainTexture = ringTex;
            Color foamTint = RealisticWaterSurfaceLibrary.GetPalette(_activePreset).FoamColor;
            wakeMat.color = new Color(foamTint.r, foamTint.g, foamTint.b, 0.72f * Mathf.Clamp01(intensity));

            var quad = GameObject.CreatePrimitive(PrimitiveType.Quad);
            SafeDestroy(quad.GetComponent<Collider>());
            quad.name = "WaterWakeRing";
            quad.transform.SetParent(_vfxRoot, false);
            quad.transform.position = worldSurfacePos;
            quad.transform.rotation = Quaternion.Euler(90f, Random.Range(0f, 360f), 0f);
            float startSc = 0.45f * Mathf.Max(0.6f, intensity);
            quad.transform.localScale = new Vector3(startSc, startSc, 1f);
            quad.GetComponent<MeshRenderer>().sharedMaterial = wakeMat;

            _activeWakes.Add(new WakeRingVfx
            {
                Root = quad,
                Mat = wakeMat,
                Age = 0f,
                Duration = 0.95f,
                StartScale = startSc,
                EndScale = startSc + 2.15f * Mathf.Max(0.6f, intensity)
            });

            // Cap seguro para performance 60 FPS WebGL
            while (_activeWakes.Count > 24)
            {
                DestroyWakeAt(0);
            }
        }

        private void PushRipplesToShader()
        {
            if (_sharedWaterMaterial == null) return;
            _sharedWaterMaterial.SetVector(PropRipple0, PackRipple(_ripples[0]));
            _sharedWaterMaterial.SetVector(PropRipple1, PackRipple(_ripples[1]));
            _sharedWaterMaterial.SetVector(PropRipple2, PackRipple(_ripples[2]));
            _sharedWaterMaterial.SetVector(PropRipple3, PackRipple(_ripples[3]));
        }

        private static Vector4 PackRipple(RippleSlot slot)
        {
            return slot.Active
                ? new Vector4(slot.WorldPos.x, slot.WorldPos.y, slot.WorldPos.z, slot.Age)
                : new Vector4(0f, -999f, 0f, 10f);
        }

        private void UpdateWakeRings(float dt)
        {
            for (int i = _activeWakes.Count - 1; i >= 0; i--)
            {
                var w = _activeWakes[i];
                w.Age += dt;
                if (w.Root == null || w.Age >= w.Duration)
                {
                    DestroyWakeAt(i);
                    continue;
                }

                float u = Mathf.Clamp01(w.Age / w.Duration);
                float ease = 1f - (1f - u) * (1f - u);
                float sc = Mathf.Lerp(w.StartScale, w.EndScale, ease);
                w.Root.transform.localScale = new Vector3(sc, sc, 1f);
                if (w.Mat != null)
                {
                    Color c = w.Mat.color;
                    c.a = (1f - u) * 0.72f;
                    w.Mat.color = c;
                }
            }
        }

        private void DestroyWakeAt(int idx)
        {
            var w = _activeWakes[idx];
            if (w.Root != null) SafeDestroy(w.Root);
            if (w.Mat != null) SafeDestroy(w.Mat);
            _activeWakes.RemoveAt(idx);
        }

        private void ClearActiveWakes()
        {
            for (int i = _activeWakes.Count - 1; i >= 0; i--)
                DestroyWakeAt(i);
        }

        private void EnsureMaterials()
        {
            if (_sharedWaterMaterial == null)
            {
                _sharedWaterMaterial = RealisticWaterSurfaceLibrary.CreateWaterMaterial(
                    _activePreset,
                    $"PD_PoolWater_{_activePreset}",
                    useUvEdgeFallback: true);
                RealisticWaterSurfaceLibrary.EnsureCameraWaterFeatures(Camera.main);
            }

            Shader lit = Shader.Find("Universal Render Pipeline/Lit")
                ?? Shader.Find("Standard")
                ?? Shader.Find("Unlit/Color");

            if (_riverbedMat == null)
            {
                _riverbedMat = new Material(lit);
                Color bedCol = new Color(0.09f, 0.14f, 0.15f, 1f);
                _riverbedMat.color = bedCol;
                if (_riverbedMat.HasProperty("_BaseColor")) _riverbedMat.SetColor("_BaseColor", bedCol);
                if (_riverbedMat.HasProperty("_Smoothness")) _riverbedMat.SetFloat("_Smoothness", 0.35f);
            }

            if (_submergedStoneMat == null)
            {
                _submergedStoneMat = new Material(lit);
                Color subCol = new Color(0.24f, 0.29f, 0.28f, 1f);
                _submergedStoneMat.color = subCol;
                if (_submergedStoneMat.HasProperty("_BaseColor")) _submergedStoneMat.SetColor("_BaseColor", subCol);
                if (_submergedStoneMat.HasProperty("_Smoothness")) _submergedStoneMat.SetFloat("_Smoothness", 0.55f);
            }

            if (_shoreStoneMat == null)
            {
                _shoreStoneMat = new Material(lit);
                Color shoreCol = new Color(0.36f, 0.37f, 0.35f, 1f);
                _shoreStoneMat.color = shoreCol;
                if (_shoreStoneMat.HasProperty("_BaseColor")) _shoreStoneMat.SetColor("_BaseColor", shoreCol);
                if (_shoreStoneMat.HasProperty("_Smoothness")) _shoreStoneMat.SetFloat("_Smoothness", 0.42f);
            }
        }

        private void OnDestroy()
        {
            ClearActiveWakes();
            SafeDestroy(_sharedWaterMaterial);
            SafeDestroy(_submergedStoneMat);
            SafeDestroy(_shoreStoneMat);
            SafeDestroy(_riverbedMat);
        }

        private static void SafeDestroy(Object obj)
        {
            if (obj == null) return;
            if (Application.isPlaying) Object.Destroy(obj);
            else Object.DestroyImmediate(obj);
        }
    }
}
