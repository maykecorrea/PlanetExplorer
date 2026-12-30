using System;
using System.Collections.Generic;
using PlanetDiscover.Backend;
using PlanetDiscover.Core.Combat;
using PlanetDiscover.Core.World;
using UnityEngine;

namespace PlanetDiscover.Presentation
{
    /// <summary>
    /// Estação interativa de santuário de lore de habitat planetário.
    /// Garante compatibilidade integral com <see cref="InteractableVisualGuard"/> (visual 3D válido e footprint menor que 24m).
    /// </summary>
    public sealed class HabitatLoreShrineStation : MonoBehaviour, IWorldInteractable
    {
        public string ShrineId = string.Empty;
        public string HabitatId = string.Empty;
        public string TitlePt = string.Empty;
        public string TitleEn = string.Empty;
        public string LoreTextPt = string.Empty;
        public string LoreTextEn = string.Empty;
        public string FallbackModelPath = string.Empty;
        public float SearchRadiusMeters = 4.5f;
        public bool IsRead;

        public float VisualSearchRadiusMeters => Mathf.Max(0.8f, SearchRadiusMeters);

        public string GetTitle(bool english)
        {
            return english && !string.IsNullOrEmpty(TitleEn) ? TitleEn : (TitlePt ?? ShrineId ?? string.Empty);
        }

        public string GetLoreText(bool english)
        {
            return english && !string.IsNullOrEmpty(LoreTextEn) ? LoreTextEn : (LoreTextPt ?? string.Empty);
        }
    }

    /// <summary>
    /// Diretor reutilizável de habitats para cenas de mundo aberto (1000m x 1000m).
    /// Avalia o habitat ativo a cada 0,25s, registra descobertas únicas com recompensa de XP e Pó de Cristal,
    /// interpola suavemente a névoa atmosférica, instancia santuários de lore 3D e fornece rótulos ao minimapa.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class PlanetaryHabitatRuntimeDirector : MonoBehaviour, IKharDunHabitatMapSource
    {
        public const float PollIntervalSeconds = 0.25f;
        public const float FogLerpSpeed = 1.8f;
        public const float MaxShrineFootprintMeters = 12f;
        public const float TargetShrineHeightMeters = 3.0f;
        public const float ShrineEmbedMeters = 0.35f;
        public const float ShrineColliderShrinkXZ = 0.82f;
        public const float ShrineMinColliderRadiusMeters = 0.45f;
        public const float ShrineMaxColliderHalfExtentMeters = 3.60f;

        private static readonly string[] SafeShrineFallbackPaths =
        {
            "Models/EnvironmentKit/Phase1/kd_obelisk_xulazar",
            "Models/EnvironmentKit/Phase1/int_ritual_altar_dais",
            "Models/EnvironmentKit/Phase1/kd_sanctuary_braziers",
            "Models/KharDun/floor_inscription_tablet",
            "Models/KharDun/prop_crystal_pedestal",
            "Models/SpaceProps/space_mothership_checkpoint_pedestal",
            "Models/SpaceProps/space_sanctum_crystal_pillar"
        };

        private GameSession _session;
        private string _planetKey = string.Empty;
        private IReadOnlyList<PlanetaryHabitatDef> _habitats;
        private Func<Vector3> _heroPosProvider;
        private Action<string, float> _toastCallback;
        private bool _isEnglish;
        private float _pollTimer;
        private bool _hasTargetFog;
        private Color _targetFogColor;
        private float _targetFogDensity;
        private Color _targetAmbientSky;
        private Color _targetAmbientEquator;
        private Color _targetAmbientGround;
        private Color _targetSunColor;
        private bool _hasCapturedBaseline;
        private Color _baselineFogColor;
        private float _baselineFogDensity;
        private Color _baselineAmbientSky;
        private Color _baselineAmbientEquator;
        private Color _baselineAmbientGround;
        private Light _baselineSunLight;
        private Color _baselineSunColor;
        private bool _initialized;

        private readonly List<HabitatLoreShrineStation> _shrineStations = new List<HabitatLoreShrineStation>();
        private readonly List<GameObject> _spawnedShrineObjects = new List<GameObject>();
        private readonly List<Material> _ownedMaterials = new List<Material>();

        public PlanetaryHabitatDef CurrentHabitat { get; private set; }
        public float CurrentMoveSpeedMultiplier =>
            CurrentHabitat != null ? PlanetaryHabitatSystem.GetMoveSpeedMultiplier(CurrentHabitat.EnvironmentEffect) : 1.0f;
        public bool IsAcidMitigated =>
            CurrentHabitat != null && PlanetaryHabitatSystem.IsAcidMitigated(CurrentHabitat.EnvironmentEffect);
        public string CurrentPolarityBonusLabel =>
            CurrentHabitat != null ? PlanetaryHabitatSystem.GetPolarityBonusLabel(CurrentHabitat.EnvironmentEffect, _isEnglish) : string.Empty;
        public int DiscoveredCount =>
            DiscoveryProgress?.DiscoveredHabitatIds != null ? DiscoveryProgress.DiscoveredHabitatIds.Count : 0;
        public int TotalHabitatCount => _habitats != null ? _habitats.Count : 0;
        public float DiscoveryFraction => TotalHabitatCount > 0 ? Mathf.Clamp01((float)DiscoveredCount / TotalHabitatCount) : 0f;
        public HabitatDiscoveryProgress DiscoveryProgress { get; private set; } = new HabitatDiscoveryProgress();
        public IReadOnlyList<HabitatLoreShrineStation> LoreShrines => _shrineStations;
        public string PlanetKey => _planetKey;

        public void Initialize(
            GameSession session,
            string planetKey,
            IReadOnlyList<PlanetaryHabitatDef> habitats,
            IReadOnlyList<HabitatLoreShrineDef> shrines,
            Func<Vector3> heroPosProvider,
            Action<string, float> toastCallback,
            bool isEnglish,
            Transform shrinesParent = null,
            Func<float, float, float> sampleGroundY = null)
        {
            ClearSpawnedShrines();
            CaptureBaselineAtmosphereIfNeeded();

            _session = session;
            _planetKey = planetKey ?? string.Empty;
            _habitats = habitats;
            _heroPosProvider = heroPosProvider;
            _toastCallback = toastCallback;
            _isEnglish = isEnglish;
            _pollTimer = PollIntervalSeconds;
            _hasTargetFog = false;
            CurrentHabitat = null;
            DiscoveryProgress = (_session != null && _session.HabitatDiscovery != null)
                ? _session.HabitatDiscovery
                : new HabitatDiscoveryProgress();
            DiscoveryProgress.EnsureInitialized();
            _initialized = true;

            if (shrinesParent != null && shrines != null && shrines.Count > 0)
            {
                BuildLoreShrines(shrinesParent, shrines, sampleGroundY);
            }

            if (_heroPosProvider != null && _habitats != null && _habitats.Count > 0)
            {
                EvaluateActiveHabitat(snapFog: true);
            }
        }

        private void CaptureBaselineAtmosphereIfNeeded()
        {
            if (_hasCapturedBaseline) return;
            _hasCapturedBaseline = true;
            _baselineFogColor = RenderSettings.fogColor;
            _baselineFogDensity = RenderSettings.fogDensity > 0.0001f ? RenderSettings.fogDensity : 0.0012f;
            _baselineAmbientSky = RenderSettings.ambientSkyColor;
            _baselineAmbientEquator = RenderSettings.ambientEquatorColor;
            _baselineAmbientGround = RenderSettings.ambientGroundColor;
            if (RenderSettings.sun != null && RenderSettings.sun.type == LightType.Directional)
            {
                _baselineSunLight = RenderSettings.sun;
                _baselineSunColor = _baselineSunLight.color;
            }
        }

        private void RestoreBaselineAtmosphere()
        {
            if (!_hasCapturedBaseline) return;
            RenderSettings.fogColor = _baselineFogColor;
            RenderSettings.fogDensity = _baselineFogDensity;
            RenderSettings.ambientSkyColor = _baselineAmbientSky;
            RenderSettings.ambientEquatorColor = _baselineAmbientEquator;
            RenderSettings.ambientGroundColor = _baselineAmbientGround;
            if (_baselineSunLight != null)
                _baselineSunLight.color = _baselineSunColor;
            _hasCapturedBaseline = false;
        }

        private void Update()
        {
            if (!_initialized) return;

            float dt = Mathf.Min(0.1f, Mathf.Max(0f, Time.unscaledDeltaTime));
            if (_hasTargetFog)
            {
                float k = 1f - Mathf.Exp(-FogLerpSpeed * dt);
                RenderSettings.fogColor = Color.Lerp(RenderSettings.fogColor, _targetFogColor, k);
                RenderSettings.fogDensity = Mathf.Lerp(RenderSettings.fogDensity, _targetFogDensity, k);
                RenderSettings.ambientSkyColor = Color.Lerp(RenderSettings.ambientSkyColor, _targetAmbientSky, k);
                RenderSettings.ambientEquatorColor = Color.Lerp(RenderSettings.ambientEquatorColor, _targetAmbientEquator, k);
                RenderSettings.ambientGroundColor = Color.Lerp(RenderSettings.ambientGroundColor, _targetAmbientGround, k);
                if (_baselineSunLight != null)
                    _baselineSunLight.color = Color.Lerp(_baselineSunLight.color, _targetSunColor, k);
            }

            _pollTimer -= dt;
            if (_pollTimer <= 0f)
            {
                _pollTimer = PollIntervalSeconds;
                EvaluateActiveHabitat(snapFog: false);
            }
        }

        /// <summary>Executa imediatamente a avaliação de habitat para a posição atual do herói.</summary>
        public void ForceEvaluateNow(bool snapFog = false)
        {
            if (!_initialized) return;
            _pollTimer = PollIntervalSeconds;
            EvaluateActiveHabitat(snapFog);
        }

        /// <summary>Preenche os rótulos de habitat para renderização no mapa expandido [M] (<see cref="IKharDunHabitatMapSource"/>).</summary>
        public void CollectHabitatLabels(List<HabitatMapLabel> into)
        {
            if (into == null || _habitats == null) return;
            for (int i = 0; i < _habitats.Count; i++)
            {
                var h = _habitats[i];
                if (h == null) continue;
                bool discovered = DiscoveryProgress != null && DiscoveryProgress.HasDiscovered(h.Id);
                into.Add(new HabitatMapLabel
                {
                    Name = h.GetName(_isEnglish),
                    WorldX = h.CenterX,
                    WorldZ = h.CenterZ,
                    Tint = new Color(h.FogTintRgb.R, h.FogTintRgb.G, h.FogTintRgb.B, 1f),
                    Discovered = discovered
                });
            }
        }

        /// <summary>Alias direto para coleta de rótulos de habitat no minimapa.</summary>
        public void GetMinimapHabitatLabels(List<HabitatMapLabel> into) => CollectHabitatLabels(into);

        /// <summary>Alias direto para preenchimento de rótulos de habitat no minimapa.</summary>
        public void PopulateMinimapHabitatLabels(List<HabitatMapLabel> into) => CollectHabitatLabels(into);

        /// <summary>Encontra o santuário de lore mais próximo dentro de <paramref name="maxDistanceMeters"/>.</summary>
        public HabitatLoreShrineStation FindNearestShrine(Vector3 worldPos, float maxDistanceMeters = 5.0f)
        {
            HabitatLoreShrineStation best = null;
            float bestDistSq = maxDistanceMeters * maxDistanceMeters;
            for (int i = 0; i < _shrineStations.Count; i++)
            {
                var st = _shrineStations[i];
                if (st == null || !st.gameObject.activeInHierarchy) continue;
                float dx = st.transform.position.x - worldPos.x;
                float dz = st.transform.position.z - worldPos.z;
                float dSq = dx * dx + dz * dz;
                if (dSq <= bestDistSq)
                {
                    bestDistSq = dSq;
                    best = st;
                }
            }
            return best;
        }

        /// <summary>Registra a leitura de um santuário de lore e dispara o toast com o texto do marco.</summary>
        public bool TryReadShrine(HabitatLoreShrineStation station, out bool isFirstRead)
        {
            isFirstRead = false;
            if (station == null) return false;
            if (DiscoveryProgress == null) DiscoveryProgress = new HabitatDiscoveryProgress();

            if (_session != null)
                _session.RecordLoreShrineRead(_planetKey, station.ShrineId, out isFirstRead);
            else
                DiscoveryProgress.TryMarkShrineRead(station.ShrineId, out isFirstRead);
            station.IsRead = true;

            string title = station.GetTitle(_isEnglish);
            string lore = station.GetLoreText(_isEnglish);
            string msg = string.IsNullOrEmpty(lore) ? $"[{title}]" : $"[{title}] {lore}";
            _toastCallback?.Invoke(msg, 5.2f);
            return true;
        }

        private void EvaluateActiveHabitat(bool snapFog)
        {
            if (_heroPosProvider == null || _habitats == null || _habitats.Count == 0) return;

            Vector3 heroPos = _heroPosProvider();
            PlanetaryHabitatDef next = PlanetaryHabitatSystem.EvaluatePrimaryHabitat(heroPos.x, heroPos.z, _habitats);
            if (next == null) return;

            bool habitatChanged = CurrentHabitat == null || !string.Equals(CurrentHabitat.Id, next.Id, StringComparison.Ordinal);
            CurrentHabitat = next;

            Color baseFogTint = new Color(next.FogTintRgb.R, next.FogTintRgb.G, next.FogTintRgb.B, 1f);
            bool hasGroundTint = IsNonZeroRgb(next.GroundTintRgb);
            bool hasLightTint = IsNonZeroRgb(next.LightTintRgb);
            Color groundCol = hasGroundTint ? new Color(next.GroundTintRgb.R, next.GroundTintRgb.G, next.GroundTintRgb.B, 1f) : baseFogTint;
            Color lightCol = hasLightTint ? new Color(next.LightTintRgb.R, next.LightTintRgb.G, next.LightTintRgb.B, 1f) : baseFogTint;

            _targetFogColor = hasGroundTint ? Color.Lerp(baseFogTint, groundCol, 0.12f) : baseFogTint;
            _targetFogDensity = ComputeTargetFogDensity(_baselineFogDensity, next.EnvironmentEffect);
            _targetAmbientSky = hasLightTint ? Color.Lerp(_baselineAmbientSky, lightCol * 0.45f, 0.22f) : _baselineAmbientSky;
            _targetAmbientEquator = (hasLightTint || hasGroundTint)
                ? Color.Lerp(_baselineAmbientEquator, Color.Lerp(groundCol, lightCol, 0.5f) * 0.36f, 0.18f)
                : _baselineAmbientEquator;
            _targetAmbientGround = hasGroundTint ? Color.Lerp(_baselineAmbientGround, groundCol * 0.30f, 0.26f) : _baselineAmbientGround;
            _targetSunColor = (_baselineSunLight != null && hasLightTint)
                ? Color.Lerp(_baselineSunColor, lightCol, 0.18f)
                : _baselineSunColor;
            _hasTargetFog = true;
            if (snapFog)
            {
                RenderSettings.fogColor = _targetFogColor;
                RenderSettings.fogDensity = _targetFogDensity;
                RenderSettings.ambientSkyColor = _targetAmbientSky;
                RenderSettings.ambientEquatorColor = _targetAmbientEquator;
                RenderSettings.ambientGroundColor = _targetAmbientGround;
                if (_baselineSunLight != null)
                    _baselineSunLight.color = _targetSunColor;
            }

            if (DiscoveryProgress == null) DiscoveryProgress = new HabitatDiscoveryProgress();
            int xp = Mathf.Max(0, next.ExplorerXpReward);
            int dust = Mathf.Max(0, next.ExplorerDustReward);
            bool isFirst = false;
            bool discovered = _session != null
                ? _session.RecordHabitatDiscovered(_planetKey, next.Id, xp, dust, out isFirst)
                : DiscoveryProgress.TryDiscoverHabitat(next.Id, out isFirst);
            if (discovered && isFirst)
            {
                CreditDiscoveryRewards(xp, dust);

                string name = next.GetName(_isEnglish);
                string subtitle = next.GetSubtitle(_isEnglish);
                string toast = _isEnglish
                    ? $"[HABITAT DISCOVERED] {name} - {subtitle} (+{xp} XP · +{dust} Dust)"
                    : $"[HABITAT DESCOBERTO] {name} - {subtitle} (+{xp} XP · +{dust} Po)";
                _toastCallback?.Invoke(toast, 4.5f);
            }
            else if (habitatChanged)
            {
                // Mantém transição silenciosa de atmosfera sem poluir a tela com toasts repetidos.
            }
        }

        private void CreditDiscoveryRewards(int xp, int dust)
        {
            if (_session == null) return;

            bool changed = false;
            if (dust > 0)
            {
                _session.CrystalDust += dust;
                changed = true;
            }

            if (xp > 0 && _session.PlayerSquad != null)
            {
                for (int i = 0; i < _session.PlayerSquad.Count; i++)
                {
                    var unit = _session.PlayerSquad[i];
                    if (unit == null || !unit.IsAlive) continue;
                    ExperienceSystem.AwardExperience(unit, xp, 0, null);
                    changed = true;
                }
            }

            if (changed)
                _session.NotifyStateChanged();
        }

        private void BuildLoreShrines(
            Transform parent,
            IReadOnlyList<HabitatLoreShrineDef> shrines,
            Func<float, float, float> sampleGroundY)
        {
            int obstacleLayer = SolidWorldPropColliders.ObstacleLayerIndex;

            for (int i = 0; i < shrines.Count; i++)
            {
                var def = shrines[i];
                if (def == null) continue;

                float y = sampleGroundY != null ? sampleGroundY(def.PosX, def.PosZ) : 0f;
                var go = new GameObject($"HabitatLoreShrine_{def.ShrineId}");
                go.transform.SetParent(parent, false);
                go.transform.position = new Vector3(def.PosX, y, def.PosZ);

                GameObject visual = InstantiateShrineVisual(go.transform, def.FallbackModelPath, def.ShrineId, out string resolvedModelPath);
                NormalizeShrineVisualScaleAndBounds(visual, go.transform.position);
                EnsureValidMaterials(visual, resolvedModelPath);
                AttachShrineCollider(go, visual, def.ShrineId, resolvedModelPath, obstacleLayer);

                var station = go.AddComponent<HabitatLoreShrineStation>();
                station.ShrineId = def.ShrineId ?? string.Empty;
                station.HabitatId = def.HabitatId ?? string.Empty;
                station.TitlePt = def.TitlePt ?? string.Empty;
                station.TitleEn = def.TitleEn ?? string.Empty;
                station.LoreTextPt = def.LoreTextPt ?? string.Empty;
                station.LoreTextEn = def.LoreTextEn ?? string.Empty;
                station.FallbackModelPath = def.FallbackModelPath ?? string.Empty;
                station.SearchRadiusMeters = 4.5f;
                station.IsRead = DiscoveryProgress != null && DiscoveryProgress.HasReadShrine(def.ShrineId);

                _shrineStations.Add(station);
                _spawnedShrineObjects.Add(go);
            }

            Physics.SyncTransforms();
        }

        private GameObject InstantiateShrineVisual(Transform parent, string preferredPath, string shrineId, out string resolvedModelPath)
        {
            resolvedModelPath = null;
            GameObject prefab = null;
            if (!string.IsNullOrEmpty(preferredPath))
            {
                prefab = Resources.Load<GameObject>(preferredPath);
                if (prefab != null)
                    resolvedModelPath = preferredPath;
            }

            if (prefab == null)
            {
                for (int i = 0; i < SafeShrineFallbackPaths.Length; i++)
                {
                    prefab = Resources.Load<GameObject>(SafeShrineFallbackPaths[i]);
                    if (prefab != null)
                    {
                        resolvedModelPath = SafeShrineFallbackPaths[i];
                        break;
                    }
                }
            }

            if (prefab != null)
            {
                var inst = Instantiate(prefab, parent, false);
                inst.name = $"ShrineVisual_{shrineId}";
                StripUnexpectedRootColliders(inst);
                return inst;
            }

            // Fallback procedural seguro para ambientes de teste sem assets carregados.
            var fallback = new GameObject($"ShrineVisual_{shrineId}");
            fallback.transform.SetParent(parent, false);

            var mat = CreateSafeShrineMaterial($"MAT_HabitatShrine_{shrineId}", new Color(0.28f, 0.72f, 0.88f, 1f), new Color(0.18f, 0.64f, 0.92f));
            var basePillar = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            basePillar.name = "ShrinePedestal";
            DestroySafe(basePillar.GetComponent<Collider>());
            basePillar.transform.SetParent(fallback.transform, false);
            basePillar.transform.localPosition = new Vector3(0f, 1.1f, 0f);
            basePillar.transform.localScale = new Vector3(0.9f, 1.1f, 0.9f);
            basePillar.GetComponent<MeshRenderer>().sharedMaterial = mat;

            var cap = GameObject.CreatePrimitive(PrimitiveType.Cube);
            cap.name = "ShrineBeacon";
            DestroySafe(cap.GetComponent<Collider>());
            cap.transform.SetParent(fallback.transform, false);
            cap.transform.localPosition = new Vector3(0f, 2.55f, 0f);
            cap.transform.localRotation = Quaternion.Euler(45f, 45f, 0f);
            cap.transform.localScale = new Vector3(0.55f, 0.55f, 0.55f);
            cap.GetComponent<MeshRenderer>().sharedMaterial = mat;

            return fallback;
        }

        private static void NormalizeShrineVisualScaleAndBounds(GameObject visual, Vector3 rootWorldPos)
        {
            if (visual == null) return;
            var renderers = visual.GetComponentsInChildren<Renderer>(true);
            if (renderers == null || renderers.Length == 0) return;

            Bounds combined = renderers[0].bounds;
            for (int i = 1; i < renderers.Length; i++)
                combined.Encapsulate(renderers[i].bounds);

            float horiz = Mathf.Max(combined.size.x, combined.size.z);
            float height = combined.size.y;
            float scale = 1f;

            if (horiz > MaxShrineFootprintMeters && horiz > 0.001f)
            {
                scale = MaxShrineFootprintMeters / horiz;
            }
            else if (height > 0.001f && height < 1.2f)
            {
                float up = TargetShrineHeightMeters / height;
                if (horiz * up > MaxShrineFootprintMeters)
                    up = MaxShrineFootprintMeters / Mathf.Max(horiz, 0.001f);
                scale = up;
            }

            if (!Mathf.Approximately(scale, 1f))
                visual.transform.localScale *= scale;

            // Recalcula e assenta a base do santuário exatamente sobre o solo do ponto.
            renderers = visual.GetComponentsInChildren<Renderer>(true);
            combined = renderers[0].bounds;
            for (int i = 1; i < renderers.Length; i++)
                combined.Encapsulate(renderers[i].bounds);

            float deltaY = (rootWorldPos.y - ShrineEmbedMeters) - combined.min.y;
            if (Mathf.Abs(deltaY) > 0.02f && Mathf.Abs(deltaY) < 25f)
            {
                Vector3 lp = visual.transform.localPosition;
                lp.y += deltaY;
                visual.transform.localPosition = lp;
            }
        }

        private void EnsureValidMaterials(GameObject visual, string resourcePath = null)
        {
            if (visual == null) return;
            PlanetDiscover.Presentation.Environment.PlanetaryDriveKitDresserBase.EnsureEnvironmentKitMaterialsHaveTextures(visual, resourcePath);
            Material fallbackMat = null;
            var renderers = visual.GetComponentsInChildren<Renderer>(true);
            for (int i = 0; i < renderers.Length; i++)
            {
                var r = renderers[i];
                if (r == null) continue;
                var mats = r.sharedMaterials;
                bool needsReplace = mats == null || mats.Length == 0;
                if (!needsReplace)
                {
                    for (int m = 0; m < mats.Length; m++)
                    {
                        if (mats[m] == null || InteractableVisualGuard.IsErrorShader(mats[m].shader))
                        {
                            needsReplace = true;
                            break;
                        }
                    }
                }
                if (!needsReplace) continue;

                if (fallbackMat == null)
                    fallbackMat = CreateSafeShrineMaterial("MAT_HabitatShrine_Fallback", new Color(0.32f, 0.72f, 0.86f, 1f), new Color(0.14f, 0.56f, 0.82f));

                int count = mats != null && mats.Length > 0 ? mats.Length : 1;
                var fixedMats = new Material[count];
                for (int m = 0; m < count; m++)
                {
                    fixedMats[m] = (mats != null && m < mats.Length && mats[m] != null && !InteractableVisualGuard.IsErrorShader(mats[m].shader))
                        ? mats[m]
                        : fallbackMat;
                }
                r.sharedMaterials = fixedMats;
            }
        }

        private Material CreateSafeShrineMaterial(string matName, Color baseColor, Color emissionColor)
        {
            Shader shader = Shader.Find("Universal Render Pipeline/Lit")
                         ?? Shader.Find("Universal Render Pipeline/Simple Lit")
                         ?? Shader.Find("Standard")
                         ?? Shader.Find("Sprites/Default");
            var mat = shader != null ? new Material(shader) : new Material(Shader.Find("Hidden/Internal-Colored"));
            mat.name = matName;
            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", baseColor);
            if (mat.HasProperty("_Color")) mat.SetColor("_Color", baseColor);
            if (mat.HasProperty("_Metallic")) mat.SetFloat("_Metallic", 0.25f);
            if (mat.HasProperty("_Smoothness")) mat.SetFloat("_Smoothness", 0.65f);
            if (mat.HasProperty("_EmissionColor"))
            {
                mat.EnableKeyword("_EMISSION");
                mat.SetColor("_EmissionColor", emissionColor);
            }
            _ownedMaterials.Add(mat);
            return mat;
        }

        private static void AttachShrineCollider(
            GameObject shrineRoot,
            GameObject visual,
            string shrineId,
            string resolvedModelPath,
            int obstacleLayer)
        {
            if (shrineRoot == null || visual == null) return;
            if (!TryComputeShrineBoundsInRootSpace(shrineRoot.transform, visual, out Bounds localBounds))
                return;

            string safeId = string.IsNullOrEmpty(shrineId) ? "shrine" : shrineId;
            var colGo = new GameObject($"ShrineCol_{safeId}");
            colGo.transform.SetParent(shrineRoot.transform, false);
            colGo.transform.localPosition = Vector3.zero;
            colGo.transform.localRotation = Quaternion.identity;
            colGo.transform.localScale = Vector3.one;
            if (obstacleLayer > 0) colGo.layer = obstacleLayer;

            if (ShouldUseShrineCapsule(resolvedModelPath))
            {
                float minXZ = Mathf.Min(localBounds.size.x, localBounds.size.z);
                float radius = Mathf.Clamp(minXZ * 0.5f * ShrineColliderShrinkXZ, ShrineMinColliderRadiusMeters, ShrineMaxColliderHalfExtentMeters);
                float height = Mathf.Max(localBounds.size.y, radius * 2f + 0.05f);

                var cap = colGo.AddComponent<CapsuleCollider>();
                cap.direction = 1;
                cap.radius = radius;
                cap.height = height;
                cap.center = new Vector3(localBounds.center.x, localBounds.min.y + height * 0.5f, localBounds.center.z);
            }
            else
            {
                float minSide = ShrineMinColliderRadiusMeters * 2f;
                float maxSide = ShrineMaxColliderHalfExtentMeters * 2f;
                float sizeX = Mathf.Clamp(localBounds.size.x * ShrineColliderShrinkXZ, minSide, maxSide);
                float sizeY = Mathf.Max(localBounds.size.y, 1.2f);
                float sizeZ = Mathf.Clamp(localBounds.size.z * ShrineColliderShrinkXZ, minSide, maxSide);

                var box = colGo.AddComponent<BoxCollider>();
                box.center = new Vector3(localBounds.center.x, localBounds.min.y + sizeY * 0.5f, localBounds.center.z);
                box.size = new Vector3(sizeX, sizeY, sizeZ);
            }
        }

        private static bool ShouldUseShrineCapsule(string resolvedModelPath)
        {
            // Fallback procedural e uma coluna cilindrica
            if (string.IsNullOrEmpty(resolvedModelPath)) return true;

            string p = resolvedModelPath.ToLowerInvariant();
            return p.IndexOf("obelisk", StringComparison.Ordinal) >= 0
                || p.IndexOf("crystal", StringComparison.Ordinal) >= 0
                || p.IndexOf("pillar", StringComparison.Ordinal) >= 0
                || p.IndexOf("pedestal", StringComparison.Ordinal) >= 0
                || p.IndexOf("lantern", StringComparison.Ordinal) >= 0
                || p.IndexOf("beacon", StringComparison.Ordinal) >= 0
                || p.IndexOf("totem", StringComparison.Ordinal) >= 0
                || p.IndexOf("stele", StringComparison.Ordinal) >= 0
                || p.IndexOf("tree", StringComparison.Ordinal) >= 0;
        }

        private static bool TryComputeShrineBoundsInRootSpace(Transform shrineRoot, GameObject visual, out Bounds rootBounds)
        {
            rootBounds = default;
            if (shrineRoot == null || visual == null) return false;

            bool any = false;
            var filters = visual.GetComponentsInChildren<MeshFilter>(false);
            for (int i = 0; i < filters.Length; i++)
            {
                var mf = filters[i];
                if (mf == null || mf.sharedMesh == null) continue;
                var mr = mf.GetComponent<MeshRenderer>();
                if (mr != null && !mr.enabled) continue;
                if (SolidWorldPropColliders.IsStaticBatchedMesh(mf, mr)) continue;

                Bounds mb = mf.sharedMesh.bounds;
                if (!IsFiniteVector(mb.center) || !IsFiniteVector(mb.extents)) continue;

                Matrix4x4 l2w = mf.transform.localToWorldMatrix;
                for (int ix = -1; ix <= 1; ix += 2)
                for (int iy = -1; iy <= 1; iy += 2)
                for (int iz = -1; iz <= 1; iz += 2)
                {
                    Vector3 worldPt = l2w.MultiplyPoint3x4(mb.center + Vector3.Scale(mb.extents, new Vector3(ix, iy, iz)));
                    if (!IsFiniteVector(worldPt)) continue;
                    Vector3 localPt = shrineRoot.InverseTransformPoint(worldPt);
                    if (!IsFiniteVector(localPt)) continue;
                    if (!any) { rootBounds = new Bounds(localPt, Vector3.zero); any = true; }
                    else rootBounds.Encapsulate(localPt);
                }
            }

            if (!any)
            {
                var renderers = visual.GetComponentsInChildren<Renderer>(false);
                for (int i = 0; i < renderers.Length; i++)
                {
                    var r = renderers[i];
                    if (r == null || !r.enabled) continue;
                    Bounds wb = r.bounds;
                    if (!IsFiniteVector(wb.center) || !IsFiniteVector(wb.extents)) continue;
                    for (int ix = -1; ix <= 1; ix += 2)
                    for (int iy = -1; iy <= 1; iy += 2)
                    for (int iz = -1; iz <= 1; iz += 2)
                    {
                        Vector3 worldPt = wb.center + Vector3.Scale(wb.extents, new Vector3(ix, iy, iz));
                        Vector3 localPt = shrineRoot.InverseTransformPoint(worldPt);
                        if (!IsFiniteVector(localPt)) continue;
                        if (!any) { rootBounds = new Bounds(localPt, Vector3.zero); any = true; }
                        else rootBounds.Encapsulate(localPt);
                    }
                }
            }

            return any
                && IsFiniteVector(rootBounds.center)
                && IsFiniteVector(rootBounds.extents)
                && rootBounds.size.sqrMagnitude > 1e-5f;
        }

        private static bool IsFiniteVector(Vector3 v)
        {
            return !float.IsNaN(v.x) && !float.IsNaN(v.y) && !float.IsNaN(v.z)
                && !float.IsInfinity(v.x) && !float.IsInfinity(v.y) && !float.IsInfinity(v.z);
        }

        private static void StripUnexpectedRootColliders(GameObject go)
        {
            if (go == null) return;
            var cols = go.GetComponentsInChildren<Collider>(true);
            for (int i = 0; i < cols.Length; i++)
            {
                var c = cols[i];
                if (c == null) continue;
                c.enabled = false;
                DestroySafe(c);
            }
        }

        private void ClearSpawnedShrines()
        {
            for (int i = 0; i < _spawnedShrineObjects.Count; i++)
            {
                if (_spawnedShrineObjects[i] != null)
                    DestroySafe(_spawnedShrineObjects[i]);
            }
            _spawnedShrineObjects.Clear();
            _shrineStations.Clear();

            for (int i = 0; i < _ownedMaterials.Count; i++)
            {
                if (_ownedMaterials[i] != null)
                    DestroySafe(_ownedMaterials[i]);
            }
            _ownedMaterials.Clear();
        }

        private static bool IsNonZeroRgb(HabitatRgb c)
        {
            return (c.R + c.G + c.B) > 0.02f;
        }

        private static float ComputeTargetFogDensity(float baselineDensity, HabitatEnvironmentEffect effect)
        {
            float baseD = Mathf.Clamp(baselineDensity > 0.0001f ? baselineDensity : 0.0012f, 0.0008f, 0.009f);
            float factor;
            switch (effect)
            {
                case HabitatEnvironmentEffect.IonicStormSquall:
                case HabitatEnvironmentEffect.AcidSporeMist:
                case HabitatEnvironmentEffect.SandstormGust:
                    factor = 1.38f;
                    break;
                case HabitatEnvironmentEffect.GeothermalUpdraft:
                case HabitatEnvironmentEffect.ChronoEchoField:
                case HabitatEnvironmentEffect.UmbralChillPolarity:
                    factor = 1.18f;
                    break;
                case HabitatEnvironmentEffect.PenumbraHarmony:
                case HabitatEnvironmentEffect.AnuLivingAura:
                case HabitatEnvironmentEffect.MirageRefraction:
                case HabitatEnvironmentEffect.ZeroGLowGravity:
                    factor = 1.08f;
                    break;
                default:
                    factor = 0.92f;
                    break;
            }
            return Mathf.Clamp(baseD * factor, 0.0006f, 0.011f);
        }

        private void OnDestroy()
        {
            RestoreBaselineAtmosphere();
            ClearSpawnedShrines();
        }

        private static void DestroySafe(UnityEngine.Object obj)
        {
            if (obj == null) return;
            if (Application.isPlaying) Destroy(obj);
            else DestroyImmediate(obj);
        }
    }
}
