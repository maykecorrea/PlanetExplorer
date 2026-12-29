using System;
using UnityEngine;

namespace PlanetDiscover.Presentation.World
{
    /// <summary>
    /// Efeito visual 3D de desabamento contínuo da caverna (Cenário C após a derrota do Colosso):
    /// gera pedaços irregulares de pedra caindo do teto ao redor do jogador em loop,
    /// batendo no chão com poeira/estilhaço e sumindo suavemente logo depois (sem collider,
    /// nunca bloqueia o movimento nem cliques).
    /// </summary>
    public sealed class CavernCollapseFallingRocksController : MonoBehaviour
    {
        private const int PoolSize = 18;
        private const float Gravity = 20.5f;
        private const float SpawnIntervalMin = 0.14f;
        private const float SpawnIntervalMax = 0.34f;
        private const float MinSpawnRadius = 2.6f;
        private const float MaxSpawnRadius = 14.5f;
        private const float SpawnHeightMin = 11.5f;
        private const float SpawnHeightMax = 18.5f;
        private const float GroundRestSeconds = 0.42f;
        private const float FadeOutSeconds = 0.55f;

        private enum RockPhase
        {
            Inactive = 0,
            Falling = 1,
            Bouncing = 2,
            FadingOut = 3
        }

        private sealed class RockChunk
        {
            public Transform Transform;
            public GameObject Go;
            public Transform DustRing;
            public Renderer DustRenderer;
            public RockPhase Phase;
            public Vector3 Velocity;
            public Vector3 AngularVelocity;
            public Vector3 BaseScale;
            public float GroundY;
            public float Timer;
        }

        private static Mesh _sharedRockMesh;
        private static Mesh _sharedDustMesh;
        private static Material _sharedRockMaterial;
        private static Material _sharedDustMaterial;

        private readonly RockChunk[] _pool = new RockChunk[PoolSize];
        private bool _poolInitialized;
        private bool _active;
        private Transform _anchor;
        private Func<Vector3, float> _groundYSampler;
        private float _spawnTimer;
        private float _shakeCooldown;
        private System.Random _rng = new System.Random(1337);

        public bool IsCollapsing => _active;
        public bool IsPaused { get; private set; }

        public void SetPaused(bool paused)
        {
            IsPaused = paused;
        }

        public int ActiveRockCount
        {
            get
            {
                if (!_poolInitialized) return 0;
                int count = 0;
                for (int i = 0; i < _pool.Length; i++)
                {
                    if (_pool[i] != null && _pool[i].Phase != RockPhase.Inactive)
                        count++;
                }
                return count;
            }
        }

        public void SetCollapseActive(bool active, Transform anchor = null, Func<Vector3, float> groundYSampler = null)
        {
            if (anchor != null) _anchor = anchor;
            if (groundYSampler != null) _groundYSampler = groundYSampler;

            if (active)
            {
                EnsurePool();
                if (!_active)
                {
                    _active = true;
                    _spawnTimer = 0.05f;
                    // Dispara uma rajada inicial imediata para o jogador perceber o desabamento no 1º instante
                    for (int i = 0; i < 4; i++)
                        SpawnOneRock(initialHeightFactor: 0.45f + i * 0.14f);
                }
            }
            else
            {
                _active = false;
                IsPaused = false;
                DeactivateAllRocks();
            }
        }

        private void Update()
        {
            if (!_poolInitialized || IsPaused) return;
            float dt = Mathf.Clamp(Time.deltaTime, 0f, 0.05f);
            if (dt <= 0f) return;

            if (_shakeCooldown > 0f)
                _shakeCooldown -= dt;

            if (_active)
            {
                _spawnTimer -= dt;
                if (_spawnTimer <= 0f)
                {
                    SpawnOneRock(1f);
                    _spawnTimer = Mathf.Lerp(SpawnIntervalMin, SpawnIntervalMax, (float)_rng.NextDouble());
                }
            }

            TickRocks(dt);
        }

        /// <summary>Permite simular o ciclo de queda/sumiço em testes EditMode sem esperar frames reais.</summary>
        public void SimulateStepForTests(float dt)
        {
            if (IsPaused) return;
            if (!_poolInitialized || dt <= 0f) return;
            if (_active)
            {
                _spawnTimer -= dt;
                if (_spawnTimer <= 0f)
                {
                    SpawnOneRock(1f);
                    _spawnTimer = 0.2f;
                }
            }
            TickRocks(dt);
        }

        private void TickRocks(float dt)
        {
            for (int i = 0; i < _pool.Length; i++)
            {
                var r = _pool[i];
                if (r == null || r.Phase == RockPhase.Inactive || r.Transform == null) continue;

                switch (r.Phase)
                {
                    case RockPhase.Falling:
                    {
                        r.Velocity.y -= Gravity * dt;
                        Vector3 pos = r.Transform.position + r.Velocity * dt;
                        r.Transform.Rotate(r.AngularVelocity * dt, Space.Self);
                        if (pos.y <= r.GroundY)
                        {
                            pos.y = r.GroundY;
                            r.Transform.position = pos;
                            r.Phase = RockPhase.Bouncing;
                            r.Timer = 0f;
                            r.Velocity = new Vector3(
                                r.Velocity.x * 0.35f,
                                Mathf.Clamp(-r.Velocity.y * 0.18f, 1.4f, 3.6f),
                                r.Velocity.z * 0.35f);
                            r.AngularVelocity *= 0.45f;
                            TriggerDustImpact(r, pos);
                        }
                        else
                        {
                            r.Transform.position = pos;
                        }
                        break;
                    }
                    case RockPhase.Bouncing:
                    {
                        r.Timer += dt;
                        r.Velocity.y -= Gravity * 0.85f * dt;
                        Vector3 pos = r.Transform.position + r.Velocity * dt;
                        if (pos.y <= r.GroundY)
                        {
                            pos.y = r.GroundY;
                            r.Velocity = Vector3.zero;
                        }
                        r.Transform.position = pos;
                        r.Transform.Rotate(r.AngularVelocity * dt, Space.Self);
                        UpdateDustRing(r, r.Timer);

                        if (r.Timer >= GroundRestSeconds)
                        {
                            r.Phase = RockPhase.FadingOut;
                            r.Timer = 0f;
                        }
                        break;
                    }
                    case RockPhase.FadingOut:
                    {
                        r.Timer += dt;
                        float t = Mathf.Clamp01(r.Timer / FadeOutSeconds);
                        float scaleFactor = Mathf.SmoothStep(1f, 0f, t);
                        r.Transform.localScale = r.BaseScale * scaleFactor;
                        UpdateDustRing(r, GroundRestSeconds + r.Timer);

                        if (t >= 1f)
                        {
                            r.Phase = RockPhase.Inactive;
                            r.Go.SetActive(false);
                            if (r.DustRing != null)
                                r.DustRing.gameObject.SetActive(false);
                        }
                        break;
                    }
                }
            }
        }

        private void TriggerDustImpact(RockChunk r, Vector3 impactPos)
        {
            if (r.DustRing != null)
            {
                r.DustRing.position = new Vector3(impactPos.x, impactPos.y + 0.06f, impactPos.z);
                r.DustRing.localScale = new Vector3(0.45f, 1f, 0.45f);
                r.DustRing.gameObject.SetActive(true);
            }

            if (IsPaused) return;
            if (_shakeCooldown <= 0f && _anchor != null && Application.isPlaying)
            {
                float dist = Vector2.Distance(
                    new Vector2(impactPos.x, impactPos.z),
                    new Vector2(_anchor.position.x, _anchor.position.z));
                if (dist <= 11f)
                {
                    _shakeCooldown = 0.85f;
                    HD2DCameraRig.TriggerGlobalMicroShake(0.18f, 0.14f);
                }
            }
        }

        private static void UpdateDustRing(RockChunk r, float elapsed)
        {
            if (r.DustRing == null || !r.DustRing.gameObject.activeSelf) return;
            float t = Mathf.Clamp01(elapsed / 0.55f);
            float radius = Mathf.Lerp(0.45f, 2.15f, t);
            r.DustRing.localScale = new Vector3(radius, 1f, radius);
            if (t >= 1f)
                r.DustRing.gameObject.SetActive(false);
        }

        private void SpawnOneRock(float initialHeightFactor)
        {
            RockChunk slot = null;
            for (int i = 0; i < _pool.Length; i++)
            {
                if (_pool[i] != null && _pool[i].Phase == RockPhase.Inactive)
                {
                    slot = _pool[i];
                    break;
                }
            }
            if (slot == null) return;

            Vector3 center = _anchor != null ? _anchor.position : transform.position;
            float angle = (float)(_rng.NextDouble() * Math.PI * 2.0);
            float radius = Mathf.Lerp(MinSpawnRadius, MaxSpawnRadius, (float)_rng.NextDouble());
            float wx = center.x + Mathf.Cos(angle) * radius;
            float wz = center.z + Mathf.Sin(angle) * radius;
            float groundY = _groundYSampler != null ? _groundYSampler(new Vector3(wx, center.y, wz)) : center.y;
            float spawnHeight = Mathf.Lerp(SpawnHeightMin, SpawnHeightMax, (float)_rng.NextDouble()) * Mathf.Clamp(initialHeightFactor, 0.25f, 1f);

            float sx = Mathf.Lerp(0.32f, 0.92f, (float)_rng.NextDouble());
            float sy = sx * Mathf.Lerp(0.65f, 1.25f, (float)_rng.NextDouble());
            float sz = sx * Mathf.Lerp(0.70f, 1.30f, (float)_rng.NextDouble());

            slot.BaseScale = new Vector3(sx, sy, sz);
            slot.GroundY = groundY + sy * 0.28f;
            slot.Transform.position = new Vector3(wx, groundY + spawnHeight, wz);
            slot.Transform.localScale = slot.BaseScale;
            slot.Transform.rotation = Quaternion.Euler(
                (float)_rng.NextDouble() * 360f,
                (float)_rng.NextDouble() * 360f,
                (float)_rng.NextDouble() * 360f);

            slot.Velocity = new Vector3(
                Mathf.Lerp(-1.1f, 1.1f, (float)_rng.NextDouble()),
                Mathf.Lerp(-2.5f, -0.5f, (float)_rng.NextDouble()),
                Mathf.Lerp(-1.1f, 1.1f, (float)_rng.NextDouble()));
            slot.AngularVelocity = new Vector3(
                Mathf.Lerp(-220f, 220f, (float)_rng.NextDouble()),
                Mathf.Lerp(-220f, 220f, (float)_rng.NextDouble()),
                Mathf.Lerp(-220f, 220f, (float)_rng.NextDouble()));
            slot.Timer = 0f;
            slot.Phase = RockPhase.Falling;
            slot.Go.SetActive(true);
            if (slot.DustRing != null)
                slot.DustRing.gameObject.SetActive(false);
        }

        private void DeactivateAllRocks()
        {
            if (!_poolInitialized) return;
            for (int i = 0; i < _pool.Length; i++)
            {
                var r = _pool[i];
                if (r == null) continue;
                r.Phase = RockPhase.Inactive;
                if (r.Go != null) r.Go.SetActive(false);
                if (r.DustRing != null) r.DustRing.gameObject.SetActive(false);
            }
        }

        private void EnsurePool()
        {
            if (_poolInitialized) return;
            EnsureSharedAssets();

            var root = new GameObject("CavernCollapseRocksPool");
            root.transform.SetParent(transform, false);

            for (int i = 0; i < PoolSize; i++)
            {
                var go = new GameObject($"CollapseRock_{i:00}");
                go.transform.SetParent(root.transform, false);
                var mf = go.AddComponent<MeshFilter>();
                mf.sharedMesh = _sharedRockMesh;
                var mr = go.AddComponent<MeshRenderer>();
                mr.sharedMaterial = _sharedRockMaterial;
                mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                mr.receiveShadows = false;
                go.SetActive(false);

                var dust = new GameObject($"CollapseDust_{i:00}");
                dust.transform.SetParent(root.transform, false);
                var dmf = dust.AddComponent<MeshFilter>();
                dmf.sharedMesh = _sharedDustMesh;
                var dmr = dust.AddComponent<MeshRenderer>();
                dmr.sharedMaterial = _sharedDustMaterial;
                dmr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                dmr.receiveShadows = false;
                dust.SetActive(false);

                _pool[i] = new RockChunk
                {
                    Go = go,
                    Transform = go.transform,
                    DustRing = dust.transform,
                    DustRenderer = dmr,
                    Phase = RockPhase.Inactive
                };
            }

            _poolInitialized = true;
        }

        private static void EnsureSharedAssets()
        {
            if (_sharedRockMesh == null)
                _sharedRockMesh = BuildFacetedRockMesh();

            if (_sharedDustMesh == null)
                _sharedDustMesh = BuildDustRingMesh();

            if (_sharedRockMaterial == null)
            {
                Shader sh = Shader.Find("Universal Render Pipeline/Lit")
                         ?? Shader.Find("Universal Render Pipeline/Simple Lit")
                         ?? Shader.Find("Standard")
                         ?? Shader.Find("Sprites/Default");
                _sharedRockMaterial = new Material(sh) { name = "PD_CollapseRockMat" };
                Color rockColor = new Color(0.22f, 0.20f, 0.25f, 1f);
                if (_sharedRockMaterial.HasProperty("_BaseColor")) _sharedRockMaterial.SetColor("_BaseColor", rockColor);
                if (_sharedRockMaterial.HasProperty("_Color")) _sharedRockMaterial.SetColor("_Color", rockColor);
                if (_sharedRockMaterial.HasProperty("_Smoothness")) _sharedRockMaterial.SetFloat("_Smoothness", 0.14f);
            }

            if (_sharedDustMaterial == null)
            {
                Shader sh = Shader.Find("Universal Render Pipeline/Unlit")
                         ?? Shader.Find("Sprites/Default")
                         ?? Shader.Find("Standard");
                _sharedDustMaterial = new Material(sh) { name = "PD_CollapseDustMat" };
                // Configura transparência real em URP/Unlit + textura radial suave (elimina o anel bege chapado opaco no chão!)
                if (_sharedDustMaterial.HasProperty("_Surface")) _sharedDustMaterial.SetFloat("_Surface", 1f);
                if (_sharedDustMaterial.HasProperty("_Blend")) _sharedDustMaterial.SetFloat("_Blend", 0f);
                if (_sharedDustMaterial.HasProperty("_SrcBlend")) _sharedDustMaterial.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.SrcAlpha);
                if (_sharedDustMaterial.HasProperty("_DstBlend")) _sharedDustMaterial.SetFloat("_DstBlend", (float)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
                if (_sharedDustMaterial.HasProperty("_ZWrite")) _sharedDustMaterial.SetFloat("_ZWrite", 0f);
                _sharedDustMaterial.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
                _sharedDustMaterial.renderQueue = 3000;
                Color dustColor = new Color(0.28f, 0.27f, 0.34f, 0.26f);
                if (_sharedDustMaterial.HasProperty("_BaseColor")) _sharedDustMaterial.SetColor("_BaseColor", dustColor);
                if (_sharedDustMaterial.HasProperty("_Color")) _sharedDustMaterial.SetColor("_Color", dustColor);
            }
        }

        /// <summary>Gera uma rocha irregular multifacetada (12 vértices / 20 triângulos tipo icosaedro deformado).</summary>
        private static Mesh BuildFacetedRockMesh()
        {
            float t = (1f + Mathf.Sqrt(5f)) * 0.5f;
            Vector3[] rawVerts =
            {
                new Vector3(-1,  t,  0), new Vector3( 1,  t,  0), new Vector3(-1, -t,  0), new Vector3( 1, -t,  0),
                new Vector3( 0, -1,  t), new Vector3( 0,  1,  t), new Vector3( 0, -1, -t), new Vector3( 0,  1, -t),
                new Vector3( t,  0, -1), new Vector3( t,  0,  1), new Vector3(-t,  0, -1), new Vector3(-t,  0,  1)
            };
            float[] jitter = { 0.88f, 1.08f, 0.94f, 1.12f, 0.85f, 1.05f, 0.90f, 1.14f, 0.92f, 1.06f, 0.86f, 1.02f };
            for (int i = 0; i < rawVerts.Length; i++)
                rawVerts[i] = rawVerts[i].normalized * (0.55f * jitter[i]);

            int[] idx =
            {
                0,11,5,  0,5,1,  0,1,7,  0,7,10, 0,10,11,
                1,5,9,   5,11,4, 11,10,2,10,7,6, 7,1,8,
                3,9,4,   3,4,2,  3,2,6,  3,6,8,  3,8,9,
                4,9,5,   2,4,11, 6,2,10, 8,6,7,  9,8,1
            };

            // Duplica vértices por face para shading facetado estilo pedra lascada
            Vector3[] verts = new Vector3[idx.Length];
            int[] tris = new int[idx.Length];
            for (int i = 0; i < idx.Length; i++)
            {
                verts[i] = rawVerts[idx[i]];
                tris[i] = i;
            }

            var mesh = new Mesh { name = "PD_CollapseRockChunkMesh" };
            mesh.vertices = verts;
            mesh.triangles = tris;
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        }

        private static Mesh BuildDustRingMesh()
        {
            const int segs = 12;
            Vector3[] verts = new Vector3[segs * 2];
            int[] tris = new int[segs * 6];
            for (int i = 0; i < segs; i++)
            {
                float a = (i / (float)segs) * Mathf.PI * 2f;
                float c = Mathf.Cos(a);
                float s = Mathf.Sin(a);
                verts[i * 2] = new Vector3(c * 0.45f, 0f, s * 0.45f);
                verts[i * 2 + 1] = new Vector3(c * 0.92f, 0f, s * 0.92f);
                int next = (i + 1) % segs;
                int b = i * 6;
                tris[b] = i * 2;
                tris[b + 1] = next * 2 + 1;
                tris[b + 2] = i * 2 + 1;
                tris[b + 3] = i * 2;
                tris[b + 4] = next * 2;
                tris[b + 5] = next * 2 + 1;
            }
            var mesh = new Mesh { name = "PD_CollapseDustRingMesh" };
            mesh.vertices = verts;
            mesh.triangles = tris;
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        }
    }
}
