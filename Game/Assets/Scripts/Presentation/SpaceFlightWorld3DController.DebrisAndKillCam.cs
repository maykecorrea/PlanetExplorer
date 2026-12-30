using System;
using System.Collections.Generic;
using PlanetDiscover.Core.Cosmos;
using PlanetDiscover.Presentation.Audio;
using PlanetDiscover.Presentation.UI;
using UnityEngine;
using UnityEngine.Rendering;

namespace PlanetDiscover.Presentation
{
    /// <summary>
    /// Motor puro de randomização anti-padronização entre as 20 peças 3D de destroços espaciais:
    /// - Garante cobertura de todo o catálogo (`0..19` -> `space_debris_01..20.fbx`) sem repetir
    ///   o mesmo conjunto entre explosões consecutivas.
    /// - Penaliza pares de silhueta próxima (`10/20` e `11/19`) para não aparecerem duplicados lado a lado.
    /// - Usa embaralhamento Fisher-Yates + memória de janela recente + sementes independentes.
    /// </summary>
    public sealed class SpaceDebrisRandomizer
    {
        public const int TotalVariantCount = 20;

        // Pares com geometria semelhante detectados na auditoria dos 20 GLBs (indices 0-based: 10/20 -> 9/19 e 11/19 -> 10/18)
        private static readonly (int A, int B)[] SimilarSilhouettePairs =
        {
            (9, 19),
            (10, 18)
        };

        private readonly System.Random _rng;
        private readonly int[] _lastUsedGeneration = new int[TotalVariantCount];
        private int _generation;

        public SpaceDebrisRandomizer(int? seed = null)
        {
            _rng = seed.HasValue ? new System.Random(seed.Value) : new System.Random(System.Environment.TickCount ^ 0x5A3C91E7);
        }

        public int NextRangeInt(int minInclusive, int maxInclusive)
        {
            if (maxInclusive <= minInclusive) return minInclusive;
            return _rng.Next(minInclusive, maxInclusive + 1);
        }

        public float NextRange(float min, float max)
        {
            return min + (float)_rng.NextDouble() * (max - min);
        }

        /// <summary>
        /// Seleciona `count` índices distintos entre `0..19` priorizando peças NÃO usadas na explosão anterior
        /// e evitando repetir silhuetas quase-idênticas no mesmo estouro.
        /// </summary>
        public int SelectRandomizedPieceIndices(int count, int[] destinationBuffer)
        {
            if (destinationBuffer == null || destinationBuffer.Length == 0) return 0;
            int clamped = Mathf.Clamp(count, 1, Mathf.Min(TotalVariantCount, destinationBuffer.Length));
            _generation++;

            // 1. Separa peças frescas (não usadas na última explosão) das recém-usadas e embaralha cada grupo
            var fresh = new List<int>(TotalVariantCount);
            var recent = new List<int>(TotalVariantCount);
            for (int i = 0; i < TotalVariantCount; i++)
            {
                if (_lastUsedGeneration[i] < _generation - 1)
                    fresh.Add(i);
                else
                    recent.Add(i);
            }

            Shuffle(fresh);
            Shuffle(recent);

            var chosen = new List<int>(clamped);
            var deferredDuplicates = new List<int>(4);

            void TryTakeFrom(List<int> source)
            {
                for (int i = 0; i < source.Count && chosen.Count < clamped; i++)
                {
                    int cand = source[i];
                    if (HasSimilarAlreadyChosen(chosen, cand))
                    {
                        deferredDuplicates.Add(cand);
                        continue;
                    }
                    chosen.Add(cand);
                }
            }

            TryTakeFrom(fresh);
            TryTakeFrom(recent);

            // Se precisar de 19 ou 20 peças (ex: explosão total da Nave-Mãe ou Boss), completa com as reservas
            Shuffle(deferredDuplicates);
            for (int i = 0; i < deferredDuplicates.Count && chosen.Count < clamped; i++)
                chosen.Add(deferredDuplicates[i]);

            // Embaralha a ordem final para que posições radiais e escalas também nunca fiquem padronizadas
            Shuffle(chosen);

            for (int i = 0; i < chosen.Count; i++)
            {
                destinationBuffer[i] = chosen[i];
                _lastUsedGeneration[chosen[i]] = _generation;
            }
            return chosen.Count;
        }

        private static bool HasSimilarAlreadyChosen(List<int> chosen, int candidate)
        {
            for (int p = 0; p < SimilarSilhouettePairs.Length; p++)
            {
                var pair = SimilarSilhouettePairs[p];
                if (candidate == pair.A && chosen.Contains(pair.B)) return true;
                if (candidate == pair.B && chosen.Contains(pair.A)) return true;
            }
            return false;
        }

        private void Shuffle(List<int> list)
        {
            for (int i = list.Count - 1; i > 0; i--)
            {
                int j = _rng.Next(i + 1);
                (list[i], list[j]) = (list[j], list[i]);
            }
        }
    }

    /// <summary>
    /// Parte 6 do Mapa Cósmico 3D — Pool de 20 Peças 3D de Destroços + Explosão da Nave do Jogador + Kill Cam Slow-Mo Anti-Enjoo:
    /// - Carrega os 20 FBXs leves (`Models/SpaceCombat/Debris/space_debris_01..20`) + mapas PBR 512x512 uma única vez
    ///   e pré-instancia um pool zero-GC de 60 slots prontos para múltiplas explosões simultâneas sem travar o FPS.
    /// - Randomização anti-repetição (`SpaceDebrisRandomizer`): 10–14 peças em inimigos, 16–20 em Bosses e na explosão da Nave-Mãe!
    /// - Pulso emissivo laranja-brasa nos primeiros 0,85s esfriando para metal queimado + rastro de fumaça/faíscas nas 4 maiores peças
    ///   + redução suave de escala até 0 após 3,5s devolvendo ao pool.
    /// - Kill Cam inteligente anti-enjoo: ativa em Elite/Boss, último inimigo da onda, crítico, a cada 5 abates ou explosão da nave,
    ///   com cooldown mínimo de 6s, slow-mo 1.0 -> 0.20x em 0.08s, close-up lateral 6–10m com FOV 65°->48°, hold 1.1s em tempo real
    ///   e retorno suave em 0.35s com restauração garantida de Time.timeScale = 1.0!
    /// </summary>
    public sealed partial class SpaceFlightWorld3DController
    {
        public const int DebrisVariantCount = SpaceDebrisRandomizer.TotalVariantCount;
        public const string DebrisModelResourcePrefix = "Models/SpaceCombat/Debris/space_debris_";
        public const string DebrisTextureResourcePrefix = "Textures/SpaceCombat/Debris/space_debris_";
        public const float KillCamCooldownSeconds = 6.0f;
        public const float KillCamSlowMoScale = 0.20f;
        public const float KillCamEnterDuration = 0.08f;
        public const float KillCamHoldDuration = 1.10f;
        public const float KillCamExitDuration = 0.35f;
        public const float DebrisEmberCooldownDuration = 0.85f;
        public const float DebrisShrinkStartSeconds = 3.50f;
        public const float DebrisTotalLifetimeSeconds = 4.15f;

        private const int PoolCopiesPerVariant = 3; // 20 x 3 = 60 peças 3D pré-instanciadas (zero GC durante explosões!)

        public event Action<SpaceHardcoreKillEvent> OnHardcoreKillEvent;

        private sealed class PooledDebrisPiece
        {
            public int VariantIndex; // 0..19
            public GameObject Root;
            public Transform VisualRoot;
            public Renderer[] Renderers;
            public Material[] RuntimeMaterials;
            public Color[] BaseOriginalColors;
            public TrailRenderer SmokeTrail;
            public TrailRenderer SparkTrail;
            public bool InUse;
            public float Age;
            public float TotalLifetime;
            public float ShrinkStartTime;
            public Vector3 Velocity;
            public Vector3 AngularVelocityDeg;
            public Vector3 InitialScale;
            public Color EmberPeakColor;
            public bool HasTrailAttached;
        }

        private enum KillCamPhase
        {
            Inactive = 0,
            Entering = 1,
            Holding = 2,
            Exiting = 3
        }

        private Transform _debrisPoolContainer;
        private readonly GameObject[] _debrisPrefabs = new GameObject[DebrisVariantCount];
        private readonly List<PooledDebrisPiece>[] _debrisPoolByVariant = new List<PooledDebrisPiece>[DebrisVariantCount];
        private readonly List<PooledDebrisPiece> _allPooledDebris = new List<PooledDebrisPiece>(DebrisVariantCount * PoolCopiesPerVariant);
        private readonly List<PooledDebrisPiece> _activeDebris = new List<PooledDebrisPiece>(64);
        private readonly SpaceDebrisRandomizer _debrisRandomizer = new SpaceDebrisRandomizer();
        private readonly int[] _debrisPickScratch = new int[DebrisVariantCount];
        private Material _debrisSmokeTrailMat;
        private Material _debrisSparkTrailMat;

        // Estado de explosão / reconstrução da Nave-Mãe do jogador
        private float _playerShipBreakupHideTimer;
        private float _playerShipRebuildAnimTimer;
        private bool _playerShipTemporarilyShattered;
        private float _lastPlayerShipBoomSfxUnscaledTime = -999f;
        private const float PlayerShipBoomSfxCooldownSec = 0.35f;

        // Estado da Kill Cam Slow-Mo Close-Up
        private KillCamPhase _killCamPhase = KillCamPhase.Inactive;
        private float _killCamPhaseTimer;
        private float _killCamCooldownRemaining;
        private Vector3 _killCamExplosionCenter;
        private Vector3 _killCamStartPos;
        private Quaternion _killCamStartRot;
        private float _killCamStartFov = 65f;
        private Vector3 _killCamAnchorOffset;
        private float _killCamOrbitDir = 1f;
        private float _killCamTargetFov = 48f;
        private bool _appliedTimeScaleSlowMo;

        // Telemetria pública para HUD e testes EditMode
        public int LoadedDebrisVariantCount { get; private set; }
        public int PooledDebrisTotalCount => _allPooledDebris.Count;
        public int ActiveDebrisCount => _activeDebris.Count;
        public int LastExplosionDebrisCount { get; private set; }
        public int TotalPlayerShipExplosions { get; private set; }
        public int TotalKillCamTriggers { get; private set; }
        public bool IsKillCamActive => _killCamPhase != KillCamPhase.Inactive;
        public float KillCamCooldownRemaining => _killCamCooldownRemaining;
        public bool IsPlayerShipTemporarilyShattered => _playerShipTemporarilyShattered;

        private void BuildSpaceDebrisPool()
        {
            ClearSpaceDebrisPool();
            if (_worldRoot == null) return;

            var containerGo = new GameObject("SpaceDebrisPool3D");
            containerGo.transform.SetParent(_worldRoot, false);
            _debrisPoolContainer = containerGo.transform;

            EnsureDebrisTrailMaterials();

            LoadedDebrisVariantCount = 0;
            for (int v = 0; v < DebrisVariantCount; v++)
            {
                _debrisPoolByVariant[v] = new List<PooledDebrisPiece>(PoolCopiesPerVariant);
                string resPath = $"{DebrisModelResourcePrefix}{(v + 1):00}";
                var prefab = Resources.Load<GameObject>(resPath);
                _debrisPrefabs[v] = prefab;
                if (prefab != null)
                    LoadedDebrisVariantCount++;

                // Pré-carrega texturas PBR 512x512 (peças 10..20 possuem albedo + normal + metallic_smoothness)
                string texBase = $"{DebrisTextureResourcePrefix}{(v + 1):00}";
                Texture2D albedo = Resources.Load<Texture2D>($"{texBase}_albedo");
                Texture2D normal = Resources.Load<Texture2D>($"{texBase}_normal");
                Texture2D metalSmooth = Resources.Load<Texture2D>($"{texBase}_metallic_smoothness");

                for (int copy = 0; copy < PoolCopiesPerVariant; copy++)
                {
                    var piece = CreatePooledDebrisInstance(v, copy, prefab, albedo, normal, metalSmooth);
                    _debrisPoolByVariant[v].Add(piece);
                    _allPooledDebris.Add(piece);
                }
            }
        }

        private void EnsureDebrisTrailMaterials()
        {
            Shader partShader = Shader.Find("Universal Render Pipeline/Particles/Unlit")
                             ?? Shader.Find("Sprites/Default")
                             ?? Shader.Find("Universal Render Pipeline/Unlit");
            Texture2D softTex = CreateSoftSpaceDustTexture();

            if (_debrisSmokeTrailMat == null && partShader != null)
            {
                // Trilha sutil de fumaça escura queimada (Alpha Blend para dar contraste contra o fogo no espaço!)
                _debrisSmokeTrailMat = new Material(partShader) { name = "Mat_DebrisSmokeTrail" };
                if (softTex != null)
                {
                    if (_debrisSmokeTrailMat.HasProperty("_BaseMap")) _debrisSmokeTrailMat.SetTexture("_BaseMap", softTex);
                    if (_debrisSmokeTrailMat.HasProperty("_MainTex")) _debrisSmokeTrailMat.SetTexture("_MainTex", softTex);
                }
                if (_debrisSmokeTrailMat.HasProperty("_BaseColor")) _debrisSmokeTrailMat.SetColor("_BaseColor", new Color(0.14f, 0.16f, 0.22f, 0.34f));
                if (_debrisSmokeTrailMat.HasProperty("_Color")) _debrisSmokeTrailMat.SetColor("_Color", new Color(0.14f, 0.16f, 0.22f, 0.34f));
                if (_debrisSmokeTrailMat.HasProperty("_Surface")) _debrisSmokeTrailMat.SetFloat("_Surface", 1f);
                if (_debrisSmokeTrailMat.HasProperty("_Blend")) _debrisSmokeTrailMat.SetFloat("_Blend", 0f);
                _debrisSmokeTrailMat.SetInt("_SrcBlend", (int)BlendMode.SrcAlpha);
                _debrisSmokeTrailMat.SetInt("_DstBlend", (int)BlendMode.OneMinusSrcAlpha);
                _debrisSmokeTrailMat.SetInt("_ZWrite", 0);
                _debrisSmokeTrailMat.renderQueue = (int)RenderQueue.Transparent + 12;
            }

            if (_debrisSparkTrailMat == null && partShader != null)
            {
                _debrisSparkTrailMat = CreateAdditiveCometParticleMat(partShader, softTex, 20);
                _debrisSparkTrailMat.name = "Mat_DebrisSparkTrail";
            }
        }

        private PooledDebrisPiece CreatePooledDebrisInstance(
            int variantIndex,
            int copyIndex,
            GameObject prefab,
            Texture2D albedo,
            Texture2D normal,
            Texture2D metalSmooth)
        {
            var root = new GameObject($"DebrisShard_v{(variantIndex + 1):00}_{copyIndex}");
            root.transform.SetParent(_debrisPoolContainer, false);

            var visualPivot = new GameObject("Visual");
            visualPivot.transform.SetParent(root.transform, false);

            GameObject meshGo;
            if (prefab != null)
            {
                meshGo = Instantiate(prefab, visualPivot.transform);
                meshGo.name = "Mesh";
                meshGo.transform.localPosition = Vector3.zero;
                meshGo.transform.localRotation = Quaternion.identity;
                FitAndCenterVisualModel(meshGo, 1.0f);
                foreach (var c in meshGo.GetComponentsInChildren<Collider>(true)) SafeDestroy(c);
            }
            else
            {
                meshGo = InstantiateSpacePropOrSmoothFallback(
                    "Models/SpaceProps/space_starmap_route_pylon",
                    "Mesh",
                    visualPivot.transform,
                    fitTargetRadius: 0.9f,
                    secondaryResourcePath: "Models/SpaceProps/space_orbital_bomb");
            }

            var renderers = meshGo.GetComponentsInChildren<Renderer>(true);
            var runtimeMats = new List<Material>(renderers.Length * 2);
            var baseColors = new List<Color>(renderers.Length * 2);
            Shader litShader = Shader.Find("Universal Render Pipeline/Lit")
                            ?? _litTemplate?.shader
                            ?? Shader.Find("Standard");

            for (int r = 0; r < renderers.Length; r++)
            {
                var ren = renderers[r];
                if (ren == null) continue;
                ren.shadowCastingMode = ShadowCastingMode.Off;
                ren.receiveShadows = false;
                ren.allowOcclusionWhenDynamic = false;

                var origMats = ren.sharedMaterials;
                int matCount = Mathf.Max(1, origMats != null ? origMats.Length : 1);
                var instanced = new Material[matCount];
                for (int m = 0; m < matCount; m++)
                {
                    Material src = (origMats != null && m < origMats.Length) ? origMats[m] : null;
                    Material clone;
                    if (albedo != null && litShader != null)
                    {
                        clone = new Material(litShader) { name = $"Mat_Debris_{variantIndex + 1:00}_{copyIndex}_{m}" };
                        clone.SetTexture("_BaseMap", albedo);
                        clone.SetTexture("_MainTex", albedo);
                        clone.SetColor("_BaseColor", Color.white);
                        if (normal != null)
                        {
                            clone.SetTexture("_BumpMap", normal);
                            clone.SetFloat("_BumpScale", 1.0f);
                            clone.EnableKeyword("_NORMALMAP");
                        }
                        if (metalSmooth != null)
                        {
                            clone.SetTexture("_MetallicGlossMap", metalSmooth);
                            clone.EnableKeyword("_METALLICSPECGLOSSMAP");
                            clone.SetFloat("_Metallic", 0.85f);
                            clone.SetFloat("_Smoothness", 0.72f);
                        }
                        else
                        {
                            clone.SetFloat("_Metallic", 0.65f);
                            clone.SetFloat("_Smoothness", 0.48f);
                        }
                    }
                    else if (src != null)
                    {
                        clone = new Material(src) { name = $"Mat_Debris_{variantIndex + 1:00}_{copyIndex}_{m}" };
                    }
                    else
                    {
                        clone = new Material(litShader ?? _litTemplate.shader);
                        clone.SetColor("_BaseColor", new Color(0.32f, 0.36f, 0.42f, 1f));
                        clone.SetFloat("_Metallic", 0.72f);
                        clone.SetFloat("_Smoothness", 0.45f);
                    }

                    clone.EnableKeyword("_EMISSION");
                    if (clone.HasProperty("_EmissionColor"))
                        clone.SetColor("_EmissionColor", Color.black);

                    Color baseCol = clone.HasProperty("_BaseColor")
                        ? clone.GetColor("_BaseColor")
                        : (clone.HasProperty("_Color") ? clone.GetColor("_Color") : new Color(0.75f, 0.78f, 0.82f, 1f));

                    instanced[m] = clone;
                    runtimeMats.Add(clone);
                    baseColors.Add(baseCol);
                }
                ren.sharedMaterials = instanced;
            }

            // Rastro de fumaça + faísca embutido no pool (ativado apenas nas 4 maiores peças de cada explosão!)
            var smokeGo = new GameObject("DebrisSmokeTrail");
            smokeGo.transform.SetParent(root.transform, false);
            var smokeTrail = smokeGo.AddComponent<TrailRenderer>();
            smokeTrail.time = 1.45f;
            smokeTrail.minVertexDistance = 0.25f;
            smokeTrail.startWidth = 0.75f;
            smokeTrail.endWidth = 1.65f;
            smokeTrail.material = _debrisSmokeTrailMat ?? _additiveTrailMat ?? _lineMat;
            smokeTrail.shadowCastingMode = ShadowCastingMode.Off;
            smokeTrail.receiveShadows = false;
            var smokeGrad = new Gradient();
            smokeGrad.SetKeys(
                new[]
                {
                    new GradientColorKey(new Color(0.30f, 0.22f, 0.18f), 0.0f),
                    new GradientColorKey(new Color(0.12f, 0.14f, 0.18f), 0.45f),
                    new GradientColorKey(new Color(0.05f, 0.06f, 0.09f), 1.0f)
                },
                new[]
                {
                    new GradientAlphaKey(0.42f, 0.0f),
                    new GradientAlphaKey(0.20f, 0.55f),
                    new GradientAlphaKey(0.00f, 1.0f)
                });
            smokeTrail.colorGradient = smokeGrad;
            smokeTrail.emitting = false;

            var sparkGo = new GameObject("DebrisEmberTrail");
            sparkGo.transform.SetParent(root.transform, false);
            var sparkTrail = sparkGo.AddComponent<TrailRenderer>();
            sparkTrail.time = 0.72f;
            sparkTrail.minVertexDistance = 0.18f;
            sparkTrail.startWidth = 0.28f;
            sparkTrail.endWidth = 0.02f;
            sparkTrail.material = _debrisSparkTrailMat ?? _additiveTrailMat ?? _lineMat;
            sparkTrail.shadowCastingMode = ShadowCastingMode.Off;
            sparkTrail.receiveShadows = false;
            var sparkGrad = new Gradient();
            sparkGrad.SetKeys(
                new[]
                {
                    new GradientColorKey(new Color(1.00f, 0.92f, 0.62f), 0.0f),
                    new GradientColorKey(new Color(1.00f, 0.48f, 0.12f), 0.40f),
                    new GradientColorKey(new Color(0.76f, 0.16f, 0.04f), 1.0f)
                },
                new[]
                {
                    new GradientAlphaKey(0.90f, 0.0f),
                    new GradientAlphaKey(0.45f, 0.50f),
                    new GradientAlphaKey(0.00f, 1.0f)
                });
            sparkTrail.colorGradient = sparkGrad;
            sparkTrail.emitting = false;

            root.SetActive(false);

            return new PooledDebrisPiece
            {
                VariantIndex = variantIndex,
                Root = root,
                VisualRoot = visualPivot.transform,
                Renderers = renderers,
                RuntimeMaterials = runtimeMats.ToArray(),
                BaseOriginalColors = baseColors.ToArray(),
                SmokeTrail = smokeTrail,
                SparkTrail = sparkTrail,
                InUse = false
            };
        }

        private PooledDebrisPiece AcquirePooledDebris(int variantIndex)
        {
            if (variantIndex < 0 || variantIndex >= DebrisVariantCount) return null;
            var bucket = _debrisPoolByVariant[variantIndex];
            if (bucket == null || bucket.Count == 0) return null;

            PooledDebrisPiece oldestInUse = null;
            float oldestAge = -1f;
            for (int i = 0; i < bucket.Count; i++)
            {
                var p = bucket[i];
                if (!p.InUse) return p;
                if (p.Age > oldestAge)
                {
                    oldestAge = p.Age;
                    oldestInUse = p;
                }
            }

            // Se todas as 3 cópias da variante estiverem voando em batalha intensa, recicla a mais antiga sem alocar!
            if (oldestInUse != null)
            {
                _activeDebris.Remove(oldestInUse);
                ReleaseDebrisToPool(oldestInUse);
            }
            return oldestInUse;
        }

        private void ReleaseDebrisToPool(PooledDebrisPiece piece)
        {
            if (piece == null) return;
            piece.InUse = false;
            piece.HasTrailAttached = false;
            if (piece.SmokeTrail != null)
            {
                piece.SmokeTrail.emitting = false;
                piece.SmokeTrail.Clear();
            }
            if (piece.SparkTrail != null)
            {
                piece.SparkTrail.emitting = false;
                piece.SparkTrail.Clear();
            }
            if (piece.Root != null)
                piece.Root.SetActive(false);
        }

        /// <summary>
        /// Spawna 10–14 peças aleatórias (ou 16–20 para Dreadnought Boss / Nave-Mãe do jogador) sorteadas das 20 peças 3D,
        /// com velocidade radial 14–32 m/s, rotação 3 eixos, pulso emissivo brasa 0.85s -> metal queimado,
        /// rastro de fumaça/faísca nas 4 maiores peças e retorno automático ao pool após 3.5s.
        /// </summary>
        public int SpawnRandomizedShipDebrisBurst(
            Vector3 explosionWorldPos,
            Vector3 inheritedVelocity,
            float shipScale,
            bool isLargeOrPlayerShip,
            Color? emberTintOverride = null)
        {
            if (_allPooledDebris.Count == 0 && _worldRoot != null)
                BuildSpaceDebrisPool();
            if (_allPooledDebris.Count == 0) return 0;

            int minPieces = isLargeOrPlayerShip ? 16 : 10;
            int maxPieces = isLargeOrPlayerShip ? 20 : 14;
            int desiredCount = _debrisRandomizer.NextRangeInt(minPieces, maxPieces);
            int pickedCount = _debrisRandomizer.SelectRandomizedPieceIndices(desiredCount, _debrisPickScratch);

            Color peakEmber = emberTintOverride ?? new Color(3.6f, 1.32f, 0.24f, 1f);
            var spawnedThisBurst = new List<(PooledDebrisPiece Piece, float ScaleMag)>(pickedCount);

            // Direções esféricas estratificadas (Fibonacci sphere + jitter aleatório) para dispersão 360° cinematográfica
            const float goldenAngle = 2.39996323f;
            float phaseOffset = _debrisRandomizer.NextRange(0f, Mathf.PI * 2f);

            for (int i = 0; i < pickedCount; i++)
            {
                int variant = _debrisPickScratch[i];
                var piece = AcquirePooledDebris(variant);
                if (piece == null || piece.Root == null) continue;

                float y = 1f - ((i + 0.5f) / pickedCount) * 2f;
                float r = Mathf.Sqrt(Mathf.Max(0f, 1f - y * y));
                float theta = goldenAngle * i + phaseOffset;
                Vector3 dir = new Vector3(Mathf.Cos(theta) * r, y, Mathf.Sin(theta) * r);
                dir = (dir + new Vector3(
                    _debrisRandomizer.NextRange(-0.32f, 0.32f),
                    _debrisRandomizer.NextRange(-0.32f, 0.32f),
                    _debrisRandomizer.NextRange(-0.32f, 0.32f))).normalized;
                if (dir.sqrMagnitude < 0.01f) dir = Vector3.up;

                // Escala variada 0.6x .. 1.3x (proporcional ao porte da nave) + leve variação orgânica de formato
                float baseRandScale = _debrisRandomizer.NextRange(0.60f, 1.32f) * Mathf.Clamp(shipScale, 0.70f, 2.40f);
                Vector3 shardScale = new Vector3(
                    baseRandScale * _debrisRandomizer.NextRange(0.88f, 1.14f),
                    baseRandScale * _debrisRandomizer.NextRange(0.88f, 1.14f),
                    baseRandScale * _debrisRandomizer.NextRange(0.88f, 1.14f));

                float radialSpeed = _debrisRandomizer.NextRange(14f, 32f) * (isLargeOrPlayerShip ? 1.18f : 1.0f);
                Vector3 spawnOffset = dir * _debrisRandomizer.NextRange(0.45f, 1.85f * Mathf.Clamp(shipScale, 0.8f, 1.9f));

                piece.InUse = true;
                piece.Age = 0f;
                piece.ShrinkStartTime = DebrisShrinkStartSeconds + _debrisRandomizer.NextRange(-0.22f, 0.28f);
                piece.TotalLifetime = piece.ShrinkStartTime + 0.65f;
                piece.Velocity = dir * radialSpeed + inheritedVelocity * 0.30f;
                piece.AngularVelocityDeg = new Vector3(
                    _debrisRandomizer.NextRange(-310f, 310f),
                    _debrisRandomizer.NextRange(-310f, 310f),
                    _debrisRandomizer.NextRange(-310f, 310f));
                piece.InitialScale = shardScale;
                piece.EmberPeakColor = peakEmber * _debrisRandomizer.NextRange(0.85f, 1.25f);
                piece.HasTrailAttached = false;

                piece.Root.transform.position = explosionWorldPos + spawnOffset;
                piece.Root.transform.rotation = Quaternion.Euler(
                    _debrisRandomizer.NextRange(0f, 360f),
                    _debrisRandomizer.NextRange(0f, 360f),
                    _debrisRandomizer.NextRange(0f, 360f));
                piece.Root.transform.localScale = shardScale;

                ApplyDebrisEmberState(piece, emberFactor01: 1.0f, charFactor01: 0.0f);

                if (piece.SmokeTrail != null) { piece.SmokeTrail.emitting = false; piece.SmokeTrail.Clear(); }
                if (piece.SparkTrail != null) { piece.SparkTrail.emitting = false; piece.SparkTrail.Clear(); }

                piece.Root.SetActive(true);
                _activeDebris.Add(piece);
                spawnedThisBurst.Add((piece, baseRandScale));
            }

            // Ativa rastro de fumaça + faíscas incandescentes nas 4 MAIORES peças desta explosão!
            spawnedThisBurst.Sort((a, b) => b.ScaleMag.CompareTo(a.ScaleMag));
            int trailLimit = Mathf.Min(4, spawnedThisBurst.Count);
            for (int t = 0; t < trailLimit; t++)
            {
                var p = spawnedThisBurst[t].Piece;
                p.HasTrailAttached = true;
                if (p.SmokeTrail != null)
                {
                    p.SmokeTrail.startWidth = Mathf.Clamp(spawnedThisBurst[t].ScaleMag * 0.65f, 0.45f, 1.45f);
                    p.SmokeTrail.endWidth = p.SmokeTrail.startWidth * 2.1f;
                    p.SmokeTrail.Clear();
                    p.SmokeTrail.emitting = true;
                }
                if (p.SparkTrail != null)
                {
                    p.SparkTrail.startWidth = Mathf.Clamp(spawnedThisBurst[t].ScaleMag * 0.26f, 0.18f, 0.56f);
                    p.SparkTrail.Clear();
                    p.SparkTrail.emitting = true;
                }
            }

            LastExplosionDebrisCount = spawnedThisBurst.Count;
            return spawnedThisBurst.Count;
        }

        /// <summary>
        /// Explosão cinematográfica da Nave-Mãe do JOGADOR com as 20 peças 3D randomizadas!
        /// Dispara automaticamente em emergência crítica de casco (fogo inimigo ou impacto de cometa)
        /// antes da IA Regenerativa reconstruir a nave sem travar o jogador.
        /// </summary>
        public int TriggerPlayerShipExplosionDebris(
            Vector3? overrideWorldPos = null,
            bool triggerKillCam = true,
            string customAlertTitlePt = null,
            string customAlertTitleEn = null,
            long xpLostOnDeath = 0,
            int levelsLostOnDeath = 0)
        {
            if (_worldRoot == null) return 0;
            Vector3 boomPos = overrideWorldPos ?? (_shipRoot != null ? _shipRoot.transform.position : SpaceOriginOffset);
            Vector3 shipVel = PhysicsWorld?.Ship != null ? ToV3(PhysicsWorld.Ship.Velocity) : Vector3.zero;

            TotalPlayerShipExplosions++;

            // 1. Bola de fogo + onda de choque ciano-laranja + estilhaçamento de 16–20 peças 3D + boom atenuado pela distância!
            SpawnSpaceExplosion(boomPos, scale: 2.15f, isBossExplosion: true);
            SpawnSpaceShockwaveRing(boomPos, Quaternion.identity, new Color(0.24f, 0.92f, 1.00f), 1.4f, 22.0f, 0.68f);
            PlayPlayerShipExplosionBoomSfx(boomPos);
            int pieces = SpawnRandomizedShipDebrisBurst(
                boomPos,
                shipVel,
                shipScale: 1.55f,
                isLargeOrPlayerShip: true,
                emberTintOverride: new Color(3.8f, 1.45f, 0.34f, 1f));

            // 2. Oculta brevemente o casco da nave do jogador durante o impacto e reconstrói via IA Regenerativa!
            if (_shipVisualPivot != null)
            {
                _shipVisualPivot.gameObject.SetActive(false);
                _playerShipTemporarilyShattered = true;
                _playerShipBreakupHideTimer = 0.85f;
                _playerShipRebuildAnimTimer = 0f;
            }

            _cameraShakeTimer = Mathf.Max(_cameraShakeTimer, 0.55f);
            _cameraShakePower = Mathf.Max(_cameraShakePower, 0.52f);

            // 3. Kill Cam dramática em câmera lenta acompanhando os destroços da própria nave!
            if (triggerKillCam)
                TryStartKillCam(boomPos, isBoss: true, isElite: true, isLastInWave: false, isCrit: true, isPlayerBreakup: true);

            // 4. Notifica o Modal Hardcore Superior com alerta de ruptura + perda de XP da sessão
            string alertTitle = !string.IsNullOrWhiteSpace(customAlertTitlePt) || !string.IsNullOrWhiteSpace(customAlertTitleEn)
                ? TLocal(customAlertTitlePt ?? customAlertTitleEn, customAlertTitleEn ?? customAlertTitlePt)
                : TLocal("NAVE-MÃE", "MOTHERSHIP");
            EmitHardcoreKillHudEvent(
                targetName: alertTitle,
                coins: 0,
                xpGain: 0,
                levelsGained: 0,
                isCrit: false,
                isBoss: false,
                isPlayerBreakup: true,
                explosionWorldPos: boomPos,
                xpLostOnDeath: xpLostOnDeath,
                levelsLostOnDeath: levelsLostOnDeath);

            return pieces;
        }

        private void PlayPlayerShipExplosionBoomSfx(Vector3 boomPos)
        {
            if (!Application.isPlaying) return;
            float now = Time.unscaledTime;
            if ((now - _lastPlayerShipBoomSfxUnscaledTime) < PlayerShipBoomSfxCooldownSec) return;
            _lastPlayerShipBoomSfxUnscaledTime = now;

            Camera listenerCam = _flightCamera != null ? _flightCamera : Camera.main;
            float dist = listenerCam != null ? Vector3.Distance(listenerCam.transform.position, boomPos) : 0f;
            float atten = Mathf.Clamp01(1f - dist / 1400f);
            float gain = Mathf.Lerp(0.18f, 1.0f, atten * atten);

            GameAudioManager.Instance?.PlaySfxResource("Audio/SFX/skills/sfx_skills_area_cosmic_01", 0.78f * gain);
            GameAudioManager.Instance?.PlaySfxResource("Audio/SFX/weapons/sfx_weapons_heavy_hit_01", 0.64f * gain);
        }

        private float ResolveActiveHullVisualRadius()
        {
            PlayableShipDefinition activeHull = _session != null ? _session.GetActivePilotShip() : null;
            return activeHull != null ? Mathf.Max(2.5f, activeHull.FlightVisualRadius) : 3.25f;
        }

        internal void ForceRestorePlayerShipVisualAfterRespawn()
        {
            _playerShipTemporarilyShattered = false;
            _playerShipBreakupHideTimer = 0f;
            _playerShipRebuildAnimTimer = 0f;
            _relocateToPlanetaryMothershipOnRebuild = false;
            if (_shipVisualPivot != null)
            {
                _shipVisualPivot.gameObject.SetActive(true);
                _shipVisualPivot.localScale = Vector3.one;
            }
        }

        private void TickSpaceDebrisPool(float dt, float unscaledDt)
        {
            // 1. Reconstrução visual da Nave-Mãe após explosão de emergência (em tempo real para não travar no slow-mo).
            // Enquanto _isSpaceShipDead estiver ativo, o casco permanece oculto nos destroços à deriva até
            // o jogador escolher Rewind ou Retornar à Nave-Mãe no Modal de Morte Espacial.
            if (_isSpaceShipDead)
            {
                if (_shipVisualPivot != null && _shipVisualPivot.gameObject.activeSelf)
                    _shipVisualPivot.gameObject.SetActive(false);
                _playerShipRebuildAnimTimer = 0f;
            }
            else if (_playerShipTemporarilyShattered && _shipVisualPivot != null)
            {
                _playerShipBreakupHideTimer -= unscaledDt;
                if (_playerShipBreakupHideTimer <= 0f)
                {
                    _playerShipTemporarilyShattered = false;
                    _shipVisualPivot.gameObject.SetActive(true);
                    _shipVisualPivot.localScale = Vector3.one * 0.18f;
                    _playerShipRebuildAnimTimer = 0.42f;
                    if (_relocateToPlanetaryMothershipOnRebuild)
                    {
                        _relocateToPlanetaryMothershipOnRebuild = false;
                        SnapCameraBehindShip();
                    }
                    if (_shipRoot != null)
                    {
                        SpawnSpaceShockwaveRing(_shipRoot.transform.position, _shipRoot.transform.rotation,
                            new Color(0.22f, 1.00f, 0.72f), 1.0f, 13.5f, 0.45f);
                        SpawnStarFlash(_shipRoot.transform.position, new Color(0.32f, 1.00f, 0.82f), 5.2f, 0.28f, lightIntensity: 6f);
                    }
                }
            }
            else if (_playerShipRebuildAnimTimer > 0f && _shipVisualPivot != null)
            {
                _playerShipRebuildAnimTimer = Mathf.Max(0f, _playerShipRebuildAnimTimer - unscaledDt);
                float u = 1f - (_playerShipRebuildAnimTimer / 0.42f);
                float ease = 1f - (1f - u) * (1f - u) * (1f - u);
                _shipVisualPivot.localScale = Vector3.one * Mathf.Lerp(0.18f, 1.0f, ease);
                if (_playerShipRebuildAnimTimer <= 0.001f)
                    _shipVisualPivot.localScale = Vector3.one;
            }

            // 2. Física + esfriamento brasa->queimado + encolhimento e retorno ao pool dos destroços 3D
            for (int i = _activeDebris.Count - 1; i >= 0; i--)
            {
                var p = _activeDebris[i];
                p.Age += dt;
                if (p.Root == null || p.Age >= p.TotalLifetime)
                {
                    ReleaseDebrisToPool(p);
                    _activeDebris.RemoveAt(i);
                    continue;
                }

                // Arrasto espacial mínimo para manter o drift fluido e dramático
                p.Velocity *= Mathf.Clamp01(1f - dt * 0.14f);
                p.Root.transform.position += p.Velocity * dt;
                p.Root.transform.Rotate(p.AngularVelocityDeg * dt, Space.Self);

                // Pulso emissivo laranja-brasa nos primeiros 0.85s esfriando gradualmente para cinza queimado
                float emberT = Mathf.Clamp01(p.Age / DebrisEmberCooldownDuration);
                float emberGlow = Mathf.Pow(1f - emberT, 1.85f);
                float charBlend = Mathf.SmoothStep(0f, 1f, emberT);
                ApplyDebrisEmberState(p, emberGlow, charBlend);

                // Desliga faíscas incandescentes quando a brasa apaga, mantendo fumaça sutil até encolher
                if (p.HasTrailAttached && p.SparkTrail != null && p.SparkTrail.emitting && p.Age > DebrisEmberCooldownDuration * 1.15f)
                    p.SparkTrail.emitting = false;

                // Redução suave de escala até 0 após ~3.5s devolvendo ao pool sem pop visual
                if (p.Age >= p.ShrinkStartTime)
                {
                    float shrinkT = Mathf.Clamp01((p.Age - p.ShrinkStartTime) / Mathf.Max(0.1f, p.TotalLifetime - p.ShrinkStartTime));
                    float s = 1f - shrinkT * shrinkT;
                    p.Root.transform.localScale = p.InitialScale * s;
                    if (p.HasTrailAttached && p.SmokeTrail != null && p.SmokeTrail.emitting)
                        p.SmokeTrail.emitting = false;
                }
            }
        }

        private static void ApplyDebrisEmberState(PooledDebrisPiece piece, float emberFactor01, float charFactor01)
        {
            if (piece?.RuntimeMaterials == null) return;
            Color emission = piece.EmberPeakColor * Mathf.Clamp01(emberFactor01);
            Color charTint = new Color(0.24f, 0.25f, 0.28f, 1f);

            for (int m = 0; m < piece.RuntimeMaterials.Length; m++)
            {
                var mat = piece.RuntimeMaterials[m];
                if (mat == null) continue;
                if (mat.HasProperty("_EmissionColor"))
                    mat.SetColor("_EmissionColor", emission);

                Color orig = (piece.BaseOriginalColors != null && m < piece.BaseOriginalColors.Length)
                    ? piece.BaseOriginalColors[m]
                    : Color.white;
                Color cooled = Color.Lerp(orig, orig * charTint + new Color(0.08f, 0.08f, 0.09f, 0f), charFactor01 * 0.65f);
                if (mat.HasProperty("_BaseColor"))
                    mat.SetColor("_BaseColor", cooled);
                else if (mat.HasProperty("_Color"))
                    mat.SetColor("_Color", cooled);
            }
        }

        // =====================================================================
        // KILL CAM INTELIGENTE ANTI-ENJOO (CLOSE-UP 6–10m + SLOW-MO 0.20x)
        // =====================================================================
        public bool ShouldTriggerKillCam(bool isBoss, bool isElite, bool isLastInWave, bool isCrit, bool isPlayerBreakup)
        {
            if (!IsActive || _flightCamera == null) return false;
            // t807u: Kill Cam (slow-mo + zoom) somente quando uma nave de JOGADOR é destruída.
            if (!SpaceKillCamRules.ShouldPlayKillCam(isPlayerBreakup)) return false;
            if (isPlayerBreakup)
                return _killCamPhase == KillCamPhase.Inactive;

            if (_killCamPhase != KillCamPhase.Inactive) return false;
            if (_killCamCooldownRemaining > 0.01f) return false;

            return isBoss || isElite || isLastInWave || isCrit || (TotalSpaceKills > 0 && TotalSpaceKills % 5 == 0);
        }

        public bool TryStartKillCam(
            Vector3 explosionWorldPos,
            bool isBoss,
            bool isElite,
            bool isLastInWave,
            bool isCrit,
            bool isPlayerBreakup = false)
        {
            if (!ShouldTriggerKillCam(isBoss, isElite, isLastInWave, isCrit, isPlayerBreakup))
                return false;

            _killCamPhase = KillCamPhase.Entering;
            _killCamPhaseTimer = 0f;
            _killCamCooldownRemaining = KillCamCooldownSeconds;
            _killCamExplosionCenter = explosionWorldPos;
            _killCamStartPos = _flightCamera.transform.position;
            _killCamStartRot = _flightCamera.transform.rotation;
            _killCamStartFov = _flightCamera.fieldOfView;
            _killCamTargetFov = isBoss || isPlayerBreakup ? 46f : 48f;
            _killCamOrbitDir = (TotalKillCamTriggers % 2 == 0) ? 1f : -1f;

            // Calcula ponto lateral de 6.5m..9.5m no lado voltado para a nave (sem atravessar a explosão!)
            Vector3 toCam = _killCamStartPos - explosionWorldPos;
            Vector3 flat = new Vector3(toCam.x, 0f, toCam.z);
            Vector3 dirFromBoom = flat.sqrMagnitude > 0.01f ? flat.normalized : Vector3.back;
            Vector3 flankRight = Vector3.Cross(Vector3.up, dirFromBoom).normalized;
            float hullScale = Mathf.Max(1f, ResolveActiveHullVisualRadius() / 3.25f);
            float baseCloseDist = isBoss || isPlayerBreakup ? 9.5f : _debrisRandomizer.NextRange(6.5f, 8.8f);
            float closeDist = Mathf.Min(65f, baseCloseDist * hullScale);
            _killCamAnchorOffset = (dirFromBoom * 0.72f + flankRight * (_killCamOrbitDir * 0.65f) + Vector3.up * 0.24f).normalized * closeDist;

            TotalKillCamTriggers++;
            return true;
        }

        private bool TryUpdateKillCam(float unscaledDt)
        {
            if (_killCamCooldownRemaining > 0f && _killCamPhase == KillCamPhase.Inactive)
                _killCamCooldownRemaining = Mathf.Max(0f, _killCamCooldownRemaining - unscaledDt);

            if (_killCamPhase == KillCamPhase.Inactive)
                return false;

            if (_flightCamera == null)
            {
                ForceEndKillCamAndRestoreTimeScale();
                return false;
            }

            EnforceSpaceCameraSettings();
            _killCamPhaseTimer += unscaledDt;

            if (_killCamPhase == KillCamPhase.Entering)
            {
                float u = Mathf.Clamp01(_killCamPhaseTimer / KillCamEnterDuration);
                float ease = 1f - (1f - u) * (1f - u);
                ApplySafeTimeScale(Mathf.Lerp(1.0f, KillCamSlowMoScale, ease));

                Vector3 targetPos = _killCamExplosionCenter + _killCamAnchorOffset;
                Quaternion targetRot = Quaternion.LookRotation((_killCamExplosionCenter - targetPos).normalized, Vector3.up);
                _flightCamera.transform.position = Vector3.Lerp(_killCamStartPos, targetPos, ease);
                _flightCamera.transform.rotation = Quaternion.Slerp(_killCamStartRot, targetRot, ease);
                _flightCamera.fieldOfView = Mathf.Lerp(_killCamStartFov, _killCamTargetFov, ease);

                if (_killCamPhaseTimer >= KillCamEnterDuration)
                {
                    _killCamPhase = KillCamPhase.Holding;
                    _killCamPhaseTimer = 0f;
                }
            }
            else if (_killCamPhase == KillCamPhase.Holding)
            {
                ApplySafeTimeScale(KillCamSlowMoScale);
                float holdU = Mathf.Clamp01(_killCamPhaseTimer / KillCamHoldDuration);
                float orbitDeg = _killCamOrbitDir * holdU * 20f;
                Vector3 orbitedOffset = Quaternion.AngleAxis(orbitDeg, Vector3.up) * _killCamAnchorOffset;
                Vector3 camPos = _killCamExplosionCenter + orbitedOffset;

                if (_cameraShakeTimer > 0f)
                {
                    _cameraShakeTimer = Mathf.Max(0f, _cameraShakeTimer - unscaledDt);
                    if (GameSettingsManager.ScreenShakeEnabled)
                        camPos += UnityEngine.Random.insideUnitSphere * (_cameraShakePower * 0.25f * Mathf.Clamp01(_cameraShakeTimer * 2.5f));
                }

                float posRotBlend = 1f - Mathf.Exp(-12f * unscaledDt);
                float fovBlend = 1f - Mathf.Exp(-10f * unscaledDt);
                _flightCamera.transform.position = Vector3.Lerp(_flightCamera.transform.position, camPos, posRotBlend);
                Quaternion lookRot = Quaternion.LookRotation((_killCamExplosionCenter - _flightCamera.transform.position).normalized, Vector3.up);
                _flightCamera.transform.rotation = Quaternion.Slerp(_flightCamera.transform.rotation, lookRot, posRotBlend);
                _flightCamera.fieldOfView = Mathf.Lerp(_flightCamera.fieldOfView, _killCamTargetFov, fovBlend);

                if (_killCamPhaseTimer >= KillCamHoldDuration)
                {
                    _killCamStartPos = _flightCamera.transform.position;
                    _killCamStartRot = _flightCamera.transform.rotation;
                    _killCamStartFov = _flightCamera.fieldOfView;
                    _killCamPhase = KillCamPhase.Exiting;
                    _killCamPhaseTimer = 0f;
                }
            }
            else if (_killCamPhase == KillCamPhase.Exiting)
            {
                float u = Mathf.Clamp01(_killCamPhaseTimer / KillCamExitDuration);
                float smooth = u * u * (3f - 2f * u);
                ApplySafeTimeScale(Mathf.Lerp(KillCamSlowMoScale, 1.0f, smooth));

                if (_shipRoot != null)
                {
                    Transform st = _shipRoot.transform;
                    float hullScale = Mathf.Max(1f, ResolveActiveHullVisualRadius() / 3.25f);
                    Vector3 chasePos = st.position - st.forward * (12.8f * hullScale) + st.up * (3.8f * hullScale);
                    Vector3 chaseLook = st.position + st.forward * (24f * hullScale);
                    Quaternion chaseRot = Quaternion.LookRotation((chaseLook - chasePos).normalized, st.up);
                    _flightCamera.transform.position = Vector3.Lerp(_killCamStartPos, chasePos, smooth);
                    _flightCamera.transform.rotation = Quaternion.Slerp(_killCamStartRot, chaseRot, smooth);
                    _flightCamera.fieldOfView = Mathf.Lerp(_killCamStartFov, Mathf.Clamp(_prevCamFov, 45f, 90f), smooth);
                }

                if (_killCamPhaseTimer >= KillCamExitDuration)
                {
                    ForceEndKillCamAndRestoreTimeScale();
                }
            }

            if (_spaceSkyDome != null)
                _spaceSkyDome.position = _flightCamera.transform.position;
            if (_deepStarsRoot != null)
                _deepStarsRoot.position = _flightCamera.transform.position;
            return true;
        }

        private void ApplySafeTimeScale(float scale)
        {
            if (!Application.isPlaying) return;
            float clamped = Mathf.Clamp(scale, 0.10f, 1.0f);
            Time.timeScale = clamped;
            _appliedTimeScaleSlowMo = clamped < 0.999f;
        }

        public void ForceEndKillCamAndRestoreTimeScale()
        {
            _killCamPhase = KillCamPhase.Inactive;
            _killCamPhaseTimer = 0f;
            if (Application.isPlaying && _appliedTimeScaleSlowMo)
            {
                Time.timeScale = 1.0f;
            }
            _appliedTimeScaleSlowMo = false;
        }

        private void EmitHardcoreKillHudEvent(
            string targetName,
            int coins,
            int xpGain,
            int levelsGained,
            bool isCrit,
            bool isBoss,
            bool isPlayerBreakup,
            Vector3 explosionWorldPos,
            long xpLostOnDeath = 0,
            int levelsLostOnDeath = 0)
        {
            int curXp = 0;
            int maxXp = 100;
            int heroLv = 1;
            float consolidatedFill01 = 1f;
            long unconsolidatedXp = 0L;
            if (_session?.PlayerSquad != null && _session.PlayerSquad.Count > 0 && _session.PlayerSquad[0] != null)
            {
                var leader = _session.PlayerSquad[0];
                heroLv = Mathf.Max(1, leader.Level);
                curXp = Mathf.Max(0, leader.Experience);
                maxXp = Mathf.Max(1, PlanetDiscover.Core.Combat.ExperienceSystem.XpForNextLevel(heroLv));
                var xpSeg = PlanetDiscover.Core.Combat.SessionUnconsolidatedXpRules.ComputeBarSegments(leader);
                consolidatedFill01 = xpSeg.ConsolidatedFill01;
                unconsolidatedXp = xpSeg.UnconsolidatedXp;
            }

            OnHardcoreKillEvent?.Invoke(new SpaceHardcoreKillEvent
            {
                TargetName = targetName,
                Coins = coins,
                XpGain = xpGain,
                Streak = Mathf.Max(1, CurrentKillStreak),
                IsCrit = isCrit,
                IsBoss = isBoss,
                IsPlayerShipBreakup = isPlayerBreakup,
                CurrentXp = curXp,
                MaxXp = maxXp,
                ConsolidatedFill01 = consolidatedFill01,
                UnconsolidatedXp = unconsolidatedXp,
                XpLostOnDeath = xpLostOnDeath,
                LevelsLostOnDeath = levelsLostOnDeath,
                LevelsGained = levelsGained,
                HeroLevel = heroLv,
                ExplosionWorldPos = explosionWorldPos
            });
        }

        private void ClearSpaceDebrisPool()
        {
            ForceEndKillCamAndRestoreTimeScale();
            _playerShipTemporarilyShattered = false;
            _playerShipBreakupHideTimer = 0f;
            _playerShipRebuildAnimTimer = 0f;
            if (_shipVisualPivot != null)
            {
                _shipVisualPivot.gameObject.SetActive(true);
                _shipVisualPivot.localScale = Vector3.one;
            }

            for (int i = 0; i < _allPooledDebris.Count; i++)
            {
                var p = _allPooledDebris[i];
                if (p?.RuntimeMaterials != null)
                {
                    for (int m = 0; m < p.RuntimeMaterials.Length; m++)
                        if (p.RuntimeMaterials[m] != null) SafeDestroy(p.RuntimeMaterials[m]);
                }
                if (p?.Root != null) SafeDestroy(p.Root);
            }
            _allPooledDebris.Clear();
            _activeDebris.Clear();
            for (int v = 0; v < DebrisVariantCount; v++)
                _debrisPoolByVariant[v]?.Clear();

            if (_debrisPoolContainer != null)
            {
                SafeDestroy(_debrisPoolContainer.gameObject);
                _debrisPoolContainer = null;
            }
            if (_debrisSmokeTrailMat != null) { SafeDestroy(_debrisSmokeTrailMat); _debrisSmokeTrailMat = null; }
            if (_debrisSparkTrailMat != null) { SafeDestroy(_debrisSparkTrailMat); _debrisSparkTrailMat = null; }
            LoadedDebrisVariantCount = 0;
        }
    }
}
