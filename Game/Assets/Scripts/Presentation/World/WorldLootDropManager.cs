using System;
using System.Collections.Generic;
using PlanetDiscover.Backend;
using PlanetDiscover.Core;
using PlanetDiscover.Core.Items;
using PlanetDiscover.Core.Monsters;
using PlanetDiscover.Presentation.Input;
using PlanetDiscover.Presentation.UI;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace PlanetDiscover.Presentation
{
    /// <summary>
    /// Gerenciador por cena dos drops físicos 3D no chão (itens 3D + pilhas escaláveis de moedas SOB).
    /// Responsável por:
    /// - Espalhar e pousar no solo caminhável os drops de monstros mortos (enquanto apenas XP vai direto);
    /// - Fornecer o drop mais próximo para o prompt AAA <c>[F]</c> (<see cref="WorldInteractPromptView"/>);
    /// - Coletar por <c>[F]</c>, clique direto no 3D ou aproximação magnética para pilhas de SOB já pousadas;
    /// - Proteger contra inventário cheio (item permanece seguro no chão sem ser perdido);
    /// - Validar cada drop contra <see cref="InteractableVisualGuard"/> em editor/dev build.
    /// </summary>
    public sealed class WorldLootDropManager : MonoBehaviour
    {
        public const int MaxActiveDropsPerScene = 96;
        public const float DefaultVacuumRadiusMeters = WorldLootDropRules.DefaultInteractRadiusMeters; // 3.2m
        private const float MaxCollectVerticalDeltaMeters = 4.5f;

        /// <summary>
        /// Quando ativo em PlayMode com <c>collectorTransform != null</c>, a interação <c>[F]</c>
        /// (<see cref="TryCollect"/> / <see cref="TryCollectNearest"/>) coleta automaticamente todos os drops
        /// elegíveis em um raio de 3,2 m ao redor do herói (QoL multi-collect vacuum).
        /// </summary>
        public bool EnablePlayModeInteractVacuum { get; set; } = true;

        private static readonly Dictionary<int, WorldLootDropManager> BySceneHandle =
            new Dictionary<int, WorldLootDropManager>();
        private static readonly List<WorldLootDropManager> ActiveManagers =
            new List<WorldLootDropManager>(4);

        private static readonly Color DefaultSobLootAccent = new Color(1.00f, 0.82f, 0.30f, 1f);
        private const int MaxLateralNearbyScan = 24;

        private struct CachedDropSnapshot
        {
            public WorldLootDrop3D Drop;
            public int Quantity;
            public int SobAmount;
            public EquipmentRarityTier RarityTier;
            public string DisplayName;

            public bool Matches(WorldLootDrop3D drop)
            {
                return ReferenceEquals(Drop, drop)
                    && drop != null
                    && Quantity == drop.Quantity
                    && SobAmount == drop.SobAmount
                    && RarityTier == drop.RarityTier
                    && string.Equals(DisplayName, drop.DisplayName, StringComparison.Ordinal);
            }

            public static CachedDropSnapshot Capture(WorldLootDrop3D drop)
            {
                return new CachedDropSnapshot
                {
                    Drop = drop,
                    Quantity = drop != null ? drop.Quantity : 0,
                    SobAmount = drop != null ? drop.SobAmount : 0,
                    RarityTier = drop != null ? drop.RarityTier : EquipmentRarityTier.Normal,
                    DisplayName = drop != null ? drop.DisplayName : null
                };
            }
        }

        private readonly List<WorldLootDrop3D> _drops = new List<WorldLootDrop3D>(32);
        private readonly List<WorldLootDrop3D> _vacuumCandidates = new List<WorldLootDrop3D>(16);
        private readonly List<float> _vacuumCandidateDistSq = new List<float>(16);
        private readonly List<float> _nearbyDistSqScratch = new List<float>(MaxLateralNearbyScan);
        private readonly List<WorldLootDrop3D> _lateralNearbyScratch = new List<WorldLootDrop3D>(MaxLateralNearbyScan);
        private readonly List<NearbyLootPromptEntry> _lateralSecondaryScratch = new List<NearbyLootPromptEntry>(GroundLootLateralLayoutRules.MaxSecondaryRows);
        private readonly List<CachedDropSnapshot> _lastLateralNearbySnapshots = new List<CachedDropSnapshot>(MaxLateralNearbyScan);
        private readonly WorldLootDrop3D[] _lateralSecondaryDropSlots = new WorldLootDrop3D[GroundLootLateralLayoutRules.MaxSecondaryRows];
        private Action[] _lateralSecondaryClickActions;
        private Action<WorldLootDrop3D> _lateralOnPickDrop;
        private WorldInteractPromptView _lastLateralPrompt;
        private CachedDropSnapshot _lastLateralFocusedSnapshot;
        private GameLanguage _lastLateralLang;
        private bool _lastLateralUsingGamepad;
        private string _lastLateralKeycap;
        private bool _lastLateralHasCallback;
        private bool _lastLateralVacuumEnabled;
        private int _lastLateralTotalNearby;
        private string _lastLateralFormatted;
        private bool _hasLateralCache;
        private Transform _container;
        private bool _hasSceneHandle;
        private int _sceneHandle;
        private int _spawnSeedCounter = 101;

        public IReadOnlyList<WorldLootDrop3D> ActiveDrops => _drops;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStaticRegistry()
        {
            BySceneHandle.Clear();
            ActiveManagers.Clear();
        }

        /// <summary>
        /// Unity (especialmente Unity 6) atribui handles NEGATIVOS para cenas carregadas em runtime
        /// (ex.: -63240, -1074). Apenas <c>!scene.IsValid()</c> (handle 0) é inválido — nunca filtrar por <c>&gt;= 0</c>.
        /// </summary>
        public static bool IsValidSceneHandle(bool sceneIsValid, int sceneHandle)
        {
            return sceneIsValid && sceneHandle != 0;
        }

        public static WorldLootDropManager FindForSceneHandle(int handle)
        {
            if (handle == 0) return null;
            return BySceneHandle.TryGetValue(handle, out var mgr) && mgr != null ? mgr : null;
        }

        public static WorldLootDropManager FindForScene(Scene scene)
        {
            if (!scene.IsValid()) return null;

            int handle = scene.handle.LegacyHandle();
            var cached = FindForSceneHandle(handle);
            if (cached != null)
                return cached;

            // Fallback seguro caso o dicionário ainda não tenha o handle indexado
            for (int i = ActiveManagers.Count - 1; i >= 0; i--)
            {
                var candidate = ActiveManagers[i];
                if (candidate == null)
                {
                    ActiveManagers.RemoveAt(i);
                    continue;
                }
                if (candidate.gameObject.scene.handle.LegacyHandle() == handle)
                {
                    candidate.RegisterForSceneHandle(handle);
                    return candidate;
                }
            }
            return null;
        }

        public static WorldLootDropManager EnsureForScene(Scene scene)
        {
            if (!scene.IsValid())
                scene = SceneManager.GetActiveScene();

            var existing = FindForScene(scene);
            if (existing != null)
                return existing;

            var go = new GameObject("WorldLootDropManager");
            if (scene.IsValid())
                SceneManager.MoveGameObjectToScene(go, scene);

            var mgr = go.AddComponent<WorldLootDropManager>();
            mgr.EnsureContainer();
            Scene boundScene = go.scene.IsValid() ? go.scene : scene;
            if (boundScene.IsValid())
                mgr.RegisterForSceneHandle(boundScene.handle.LegacyHandle());
            return mgr;
        }

        private void Awake()
        {
            if (!ActiveManagers.Contains(this))
                ActiveManagers.Add(this);
            if (gameObject.scene.IsValid())
                RegisterForSceneHandle(gameObject.scene.handle.LegacyHandle());
        }

        public void RegisterForSceneHandle(int handle)
        {
            if (_hasSceneHandle && _sceneHandle != handle
                && BySceneHandle.TryGetValue(_sceneHandle, out var prev) && prev == this)
            {
                BySceneHandle.Remove(_sceneHandle);
            }
            _sceneHandle = handle;
            _hasSceneHandle = true;
            BySceneHandle[handle] = this;
        }

        private void EnsureContainer()
        {
            if (_container != null) return;
            var c = new GameObject("WorldLootDropsRoot");
            c.transform.SetParent(transform, false);
            _container = c.transform;
        }

        private void OnDestroy()
        {
            ActiveManagers.Remove(this);
            if (_hasSceneHandle && BySceneHandle.TryGetValue(_sceneHandle, out var cur) && cur == this)
                BySceneHandle.Remove(_sceneHandle);
            _hasSceneHandle = false;
            _drops.Clear();
            _vacuumCandidates.Clear();
            _vacuumCandidateDistSq.Clear();
            ClearLateralPromptCache();
        }

        private void ClearLateralPromptCache()
        {
            _nearbyDistSqScratch.Clear();
            _lateralNearbyScratch.Clear();
            _lateralSecondaryScratch.Clear();
            _lastLateralNearbySnapshots.Clear();
            for (int i = 0; i < _lateralSecondaryDropSlots.Length; i++)
                _lateralSecondaryDropSlots[i] = null;
            _lateralSecondaryClickActions = null;
            _lateralOnPickDrop = null;
            _lastLateralPrompt = null;
            _lastLateralFocusedSnapshot = default;
            _lastLateralKeycap = null;
            _lastLateralFormatted = null;
            _hasLateralCache = false;
        }

        private void Update()
        {
            if (!Application.isPlaying) return;
            for (int i = _drops.Count - 1; i >= 0; i--)
            {
                var d = _drops[i];
                if (d == null)
                {
                    _drops.RemoveAt(i);
                    continue;
                }
                if (d.CanCollect && d.MaxLifetimeSeconds > 0f && d.TotalAge >= d.MaxLifetimeSeconds)
                {
                    Destroy(d.gameObject);
                    _drops.RemoveAt(i);
                }
            }
        }

        /// <summary>
        /// Dropa no chão a pilha 3D de SOB (se &gt; 0) e todos os itens 3D sorteados de um monstro morto.
        /// Nunca credita diretamente na bolsa/carteira — o jogador coleta andando sobre SOB ou via [F]/clique.
        /// </summary>
        public List<WorldLootDrop3D> SpawnMonsterLootDrops(
            Vector3 monsterWorldPos,
            int sobAmount,
            IList<RolledDropResult> itemDrops,
            Func<Vector3, float, float> groundYSampler = null,
            Func<Vector3, bool> walkableCheck = null)
        {
            EnsureContainer();
            PruneNulls();

            var spawned = new List<WorldLootDrop3D>(4);
            var validItems = new List<RolledDropResult>(itemDrops != null ? itemDrops.Count : 0);
            if (itemDrops != null)
            {
                for (int i = 0; i < itemDrops.Count; i++)
                {
                    var d = itemDrops[i];
                    if (d == null || string.IsNullOrWhiteSpace(d.ItemId) || d.Quantity <= 0) continue;
                    validItems.Add(d);
                }
            }

            int totalCount = (sobAmount > 0 ? 1 : 0) + validItems.Count;
            if (totalCount == 0) return spawned;

            int baseSeed = unchecked(++_spawnSeedCounter * 7919 + Mathf.RoundToInt(monsterWorldPos.x * 13f) + Mathf.RoundToInt(monsterWorldPos.z * 29f));
            var offsets = WorldLootDropRules.ComputeDropScatterOffsets(totalCount, baseSeed);
            int idx = 0;

            if (sobAmount > 0)
            {
                var off = offsets[idx++];
                Vector3 land = ResolveGroundedDropPoint(monsterWorldPos, off.X, off.Z, groundYSampler, walkableCheck);
                var go = new GameObject($"WorldDrop_SOB_{sobAmount}");
                go.transform.SetParent(_container, false);
                var drop = go.AddComponent<WorldLootDrop3D>();
                drop.ConfigureAsSobPile(sobAmount, monsterWorldPos, land, off.ArcPeakHeight, off.TravelSeconds, baseSeed + 17);
                RegisterDrop(drop);
                spawned.Add(drop);
            }

            for (int i = 0; i < validItems.Count; i++)
            {
                var item = validItems[i];
                var off = offsets[Mathf.Min(idx++, offsets.Length - 1)];
                Vector3 land = ResolveGroundedDropPoint(monsterWorldPos, off.X, off.Z, groundYSampler, walkableCheck);
                var go = new GameObject($"WorldDrop_{item.ItemId}");
                go.transform.SetParent(_container, false);
                var drop = go.AddComponent<WorldLootDrop3D>();
                drop.ConfigureAsItem(item.ItemId, item.Quantity, item.RarityTier, monsterWorldPos, land, off.ArcPeakHeight, off.TravelSeconds, baseSeed + 53 * (i + 1));
                RegisterDrop(drop);
                spawned.Add(drop);
            }

            return spawned;
        }

        public WorldLootDrop3D FindNearestCollectible(Vector3 heroPos, float maxRadiusMeters = WorldLootDropRules.DefaultInteractRadiusMeters)
        {
            if (float.IsNaN(maxRadiusMeters) || maxRadiusMeters <= 0f)
                return null;

            PruneNulls();
            WorldLootDrop3D best = null;
            float bestDistSq = maxRadiusMeters * maxRadiusMeters;

            for (int i = 0; i < _drops.Count; i++)
            {
                var d = _drops[i];
                if (d == null || !d.CanCollect || !d.gameObject.activeInHierarchy) continue;
                Vector3 p = d.transform.position;
                if (Mathf.Abs(p.y - heroPos.y) > MaxCollectVerticalDeltaMeters) continue;
                float dx = p.x - heroPos.x;
                float dz = p.z - heroPos.z;
                float dSq = dx * dx + dz * dz;
                if (dSq <= bestDistSq)
                {
                    bestDistSq = dSq;
                    best = d;
                }
            }
            return best;
        }

        /// <summary>
        /// Preenche <paramref name="results"/> com drops coletáveis ativos dentro do raio XZ <paramref name="radiusMeters"/>
        /// e <c>|dy| &lt;= 4.5m</c>, ordenados do mais próximo ao mais distante e limitados a <paramref name="maxResults"/>.
        /// Zero alocações de GC por chamada.
        /// </summary>
        public void FillNearbyCollectibles(
            Vector3 heroPos,
            float radiusMeters,
            List<WorldLootDrop3D> results,
            int maxResults = 8)
        {
            if (results == null) return;
            results.Clear();
            if (float.IsNaN(radiusMeters) || float.IsInfinity(radiusMeters) || radiusMeters <= 0f || maxResults <= 0)
                return;

            PruneNulls();
            _nearbyDistSqScratch.Clear();
            float rSq = radiusMeters * radiusMeters;

            for (int i = 0; i < _drops.Count; i++)
            {
                var d = _drops[i];
                if (d == null || !d.CanCollect || !d.gameObject.activeInHierarchy) continue;
                Vector3 p = d.transform.position;
                if (Mathf.Abs(p.y - heroPos.y) > MaxCollectVerticalDeltaMeters) continue;
                float dx = p.x - heroPos.x;
                float dz = p.z - heroPos.z;
                float dSq = dx * dx + dz * dz;
                if (dSq > rSq) continue;

                if (results.Count == maxResults && dSq >= _nearbyDistSqScratch[maxResults - 1])
                    continue;

                int insertIdx = results.Count;
                if (insertIdx < maxResults)
                {
                    results.Add(d);
                    _nearbyDistSqScratch.Add(dSq);
                }
                else
                {
                    insertIdx = maxResults - 1;
                    results[insertIdx] = d;
                    _nearbyDistSqScratch[insertIdx] = dSq;
                }

                while (insertIdx > 0 && _nearbyDistSqScratch[insertIdx - 1] > dSq)
                {
                    results[insertIdx] = results[insertIdx - 1];
                    _nearbyDistSqScratch[insertIdx] = _nearbyDistSqScratch[insertIdx - 1];
                    results[insertIdx - 1] = d;
                    _nearbyDistSqScratch[insertIdx - 1] = dSq;
                    insertIdx--;
                }
            }

            _nearbyDistSqScratch.Clear();
        }

        /// <summary>
        /// Configura o prompt lateral direito compartilhado (<see cref="WorldPromptDockMode.RightRailBelowQuest"/>)
        /// para drops 3D de monstros/chão com localização nos 7 idiomas, contagem de saque próximo,
        /// bônus de aspiração e até 3 linhas secundárias clicáveis — com cache para zero GC em regime estável.
        /// </summary>
        public void ConfigureLateralLootPrompt(
            WorldInteractPromptView prompt,
            WorldLootDrop3D focusedDrop,
            Vector3 heroPos,
            float radiusMeters,
            GameLanguage lang,
            Action<WorldLootDrop3D> onPickDrop)
        {
            if (prompt == null || focusedDrop == null)
                return;
            if (!focusedDrop.CanCollect)
            {
                prompt.Hide(Time.unscaledDeltaTime);
                return;
            }

            bool dockChanged = prompt.DockMode != WorldPromptDockMode.RightRailBelowQuest;
            prompt.SetDockMode(WorldPromptDockMode.RightRailBelowQuest);

            FillNearbyCollectibles(heroPos, radiusMeters, _lateralNearbyScratch, MaxLateralNearbyScan);

            bool focusedIncluded = false;
            for (int i = 0; i < _lateralNearbyScratch.Count; i++)
            {
                if (_lateralNearbyScratch[i] == focusedDrop)
                {
                    focusedIncluded = true;
                    break;
                }
            }
            int totalNearby = focusedIncluded ? _lateralNearbyScratch.Count : _lateralNearbyScratch.Count + 1;

            bool usingGamepad = DesktopInputRouter.IsUsingGamepad;
            string keyGlyph = usingGamepad
                ? DesktopInputRouter.GetGlyphLabel(DesktopActionGlyph.ConfirmOrInteract)
                : null;
            string keycap = usingGamepad
                ? StripBrackets(keyGlyph)
                : GameInputBindings.KeycapOf(GameInputAction.Interact);

            _lateralOnPickDrop = onPickDrop;
            bool hasCallback = onPickDrop != null;
            bool vacuumEnabled = EnablePlayModeInteractVacuum;

            bool needsRebuild = dockChanged
                || !_hasLateralCache
                || !ReferenceEquals(_lastLateralPrompt, prompt)
                || !_lastLateralFocusedSnapshot.Matches(focusedDrop)
                || _lastLateralLang != lang
                || _lastLateralUsingGamepad != usingGamepad
                || !string.Equals(_lastLateralKeycap, keycap, StringComparison.Ordinal)
                || _lastLateralHasCallback != hasCallback
                || _lastLateralVacuumEnabled != vacuumEnabled
                || _lastLateralTotalNearby != totalNearby
                || _lastLateralNearbySnapshots.Count != _lateralNearbyScratch.Count;

            if (!needsRebuild)
            {
                for (int i = 0; i < _lateralNearbyScratch.Count; i++)
                {
                    if (!_lastLateralNearbySnapshots[i].Matches(_lateralNearbyScratch[i]))
                    {
                        needsRebuild = true;
                        break;
                    }
                }
            }

            if (needsRebuild)
            {
                _hasLateralCache = true;
                _lastLateralPrompt = prompt;
                _lastLateralFocusedSnapshot = CachedDropSnapshot.Capture(focusedDrop);
                _lastLateralLang = lang;
                _lastLateralUsingGamepad = usingGamepad;
                _lastLateralKeycap = keycap;
                _lastLateralHasCallback = hasCallback;
                _lastLateralVacuumEnabled = vacuumEnabled;
                _lastLateralTotalNearby = totalNearby;

                _lastLateralNearbySnapshots.Clear();
                for (int i = 0; i < _lateralNearbyScratch.Count; i++)
                    _lastLateralNearbySnapshots.Add(CachedDropSnapshot.Capture(_lateralNearbyScratch[i]));

                string focusedName = FormatDropItemName(focusedDrop, lang);
                int focusedQty = focusedDrop.Kind == WorldLootKind.SobCoins ? 1 : focusedDrop.Quantity;
                string pickupAction = GroundLootLocalizationCatalog.FormatPickupAction(focusedName, focusedQty, lang);
                _lastLateralFormatted = usingGamepad
                    ? (string.IsNullOrEmpty(keyGlyph) ? pickupAction : keyGlyph + " " + pickupAction)
                    : GameInputBindings.FormatInteractPrompt(pickupAction);

                EnsureLateralClickActions();
                _lateralSecondaryScratch.Clear();
                for (int i = 0; i < _lateralSecondaryDropSlots.Length; i++)
                    _lateralSecondaryDropSlots[i] = null;

                if (totalNearby > 1)
                {
                    int slot = 0;
                    int maxSecondary = _lateralSecondaryDropSlots.Length;
                    for (int i = 0; i < _lateralNearbyScratch.Count && slot < maxSecondary; i++)
                    {
                        var candidate = _lateralNearbyScratch[i];
                        if (candidate == null || candidate == focusedDrop) continue;
                        _lateralSecondaryDropSlots[slot] = candidate;
                        string rowLabel = BuildSecondaryDropLabel(candidate, lang);
                        Color rowAccent = candidate.PromptAccentColor ?? DefaultSobLootAccent;
                        Action rowClick = hasCallback ? _lateralSecondaryClickActions[slot] : null;
                        _lateralSecondaryScratch.Add(new NearbyLootPromptEntry(rowLabel, rowAccent, rowClick));
                        slot++;
                    }
                }

                string headerText = null;
                string countBadgeText = null;
                string vacuumBonusText = null;
                string overflowText = null;
                if (totalNearby > 1)
                {
                    headerText = GroundLootLocalizationCatalog.SectionHeader(lang);
                    countBadgeText = GroundLootLocalizationCatalog.FormatNearbyCount(totalNearby, lang);
                    if (vacuumEnabled)
                        vacuumBonusText = GroundLootLocalizationCatalog.FormatVacuumBonus(totalNearby - 1, lang);
                    int hiddenCount = totalNearby - 1 - _lateralSecondaryScratch.Count;
                    if (hiddenCount > 0)
                        overflowText = GroundLootLocalizationCatalog.FormatOverflowMore(hiddenCount, lang);
                }

                string hintText = GroundLootLocalizationCatalog.FormatKeyOrClickHint(keycap, lang);
                bool useUnicodeFallbackFont = GroundLootLocalizationCatalog.RequiresUnicodeFallbackFont(lang);
                prompt.SetLateralLootContext(
                    headerText,
                    countBadgeText,
                    vacuumBonusText,
                    hintText,
                    _lateralSecondaryScratch,
                    overflowText,
                    useUnicodeFallbackFont);
            }

            prompt.SetAccentOverride(focusedDrop.PromptAccentColor);
            prompt.Tick(null, Vector3.zero, _lastLateralFormatted, true, Time.unscaledDeltaTime, textAlreadyLocalized: true);
        }

        private void EnsureLateralClickActions()
        {
            if (_lateralSecondaryClickActions != null) return;
            int count = _lateralSecondaryDropSlots.Length;
            _lateralSecondaryClickActions = new Action[count];
            for (int i = 0; i < count; i++)
            {
                int slotIndex = i;
                _lateralSecondaryClickActions[i] = () => InvokeLateralSecondarySlot(slotIndex);
            }
        }

        private void InvokeLateralSecondarySlot(int slotIndex)
        {
            if (slotIndex < 0 || slotIndex >= _lateralSecondaryDropSlots.Length) return;
            var target = _lateralSecondaryDropSlots[slotIndex];
            if (target != null && target.CanCollect)
                _lateralOnPickDrop?.Invoke(target);
        }

        private static string FormatDropItemName(WorldLootDrop3D drop, GameLanguage lang)
        {
            if (drop.Kind == WorldLootKind.SobCoins)
                return string.IsNullOrEmpty(drop.DisplayName) ? $"{drop.SobAmount:N0} SOB" : drop.DisplayName;

            string rawName = string.IsNullOrWhiteSpace(drop.DisplayName) ? drop.ItemId : drop.DisplayName;
            string translated = GroundLootLocalizationCatalog.TranslateItemNameReadOnly(rawName, lang);
            return string.IsNullOrWhiteSpace(translated) ? (string.IsNullOrWhiteSpace(rawName) ? "Item" : rawName) : translated;
        }

        private static string BuildSecondaryDropLabel(WorldLootDrop3D drop, GameLanguage lang)
        {
            string name = FormatDropItemName(drop, lang);
            if (drop.Kind == WorldLootKind.SobCoins || drop.Quantity <= 1)
                return name;
            return $"{name} ×{drop.Quantity}";
        }

        private static string StripBrackets(string keyGlyph)
        {
            if (string.IsNullOrWhiteSpace(keyGlyph))
                return "F";
            string trimmed = keyGlyph.Trim();
            if (trimmed.Length >= 2 && trimmed[0] == '[' && trimmed[trimmed.Length - 1] == ']')
                return trimmed.Substring(1, trimmed.Length - 2).Trim();
            return trimmed;
        }

        /// <summary>
        /// Coleta automática magnética de pilhas de SOB depois que já caíram e assentaram visivelmente no chão
        /// quando o herói caminha diretamente sobre a pilha. Itens 3D continuam aguardando [F] ou clique.
        /// </summary>
        public int TickSobAutoMagnet(
            Vector3 heroPos,
            Transform collectorTransform,
            GameSession session,
            Action<string> onToast = null)
        {
            if (session == null || session.Inventory == null) return 0;
            PruneNulls();

            int collectedCount = 0;
            float rSq = WorldLootDropRules.SobAutoMagnetRadiusMeters * WorldLootDropRules.SobAutoMagnetRadiusMeters;
            for (int i = _drops.Count - 1; i >= 0; i--)
            {
                var d = _drops[i];
                if (d == null || !d.CanAutoMagnetCollect || !d.gameObject.activeInHierarchy) continue;
                Vector3 p = d.transform.position;
                if (Mathf.Abs(p.y - heroPos.y) > 3.5f) continue;
                float dx = p.x - heroPos.x;
                float dz = p.z - heroPos.z;
                if (dx * dx + dz * dz <= rSq)
                {
                    if (TryCollectSingle(d, session, collectorTransform, onToast))
                        collectedCount++;
                }
            }
            return collectedCount;
        }

        /// <summary>Permite clicar diretamente em qualquer item 3D ou pilha de SOB no chão para coletar.</summary>
        public bool TryHandleMouseClick(
            Camera cam,
            Vector2 screenPos,
            Vector3 heroPos,
            Transform collectorTransform,
            GameSession session,
            Action<string> onToast = null,
            float maxPickupRadiusMeters = WorldLootDropRules.DefaultClickPickupRadiusMeters)
        {
            if (cam == null || session == null) return false;
            Ray ray = cam.ScreenPointToRay(screenPos);
            var hits = Physics.RaycastAll(ray, 150f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Collide);
            if (hits == null || hits.Length == 0) return false;

            WorldLootDrop3D bestHit = null;
            float bestRayDist = float.MaxValue;
            for (int i = 0; i < hits.Length; i++)
            {
                var col = hits[i].collider;
                if (col == null) continue;
                var drop = col.GetComponentInParent<WorldLootDrop3D>();
                if (drop == null || !drop.CanCollect) continue;
                if (hits[i].distance < bestRayDist)
                {
                    bestRayDist = hits[i].distance;
                    bestHit = drop;
                }
            }

            if (bestHit == null) return false;
            float flatDist = Vector2.Distance(
                new Vector2(heroPos.x, heroPos.z),
                new Vector2(bestHit.transform.position.x, bestHit.transform.position.z));
            if (flatDist > maxPickupRadiusMeters)
                return false; // deixa o clique-para-mover aproximar o herói até o item

            return TryCollectSingle(bestHit, session, collectorTransform, onToast);
        }

        public int CountCollectiblesInRadius(Vector3 originPos, float radiusMeters = DefaultVacuumRadiusMeters)
        {
            if (float.IsNaN(radiusMeters) || radiusMeters <= 0f)
                return 0;

            PruneNulls();
            float rSq = radiusMeters * radiusMeters;
            int count = 0;
            for (int i = 0; i < _drops.Count; i++)
            {
                var d = _drops[i];
                if (d == null || !d.CanCollect || !d.gameObject.activeInHierarchy) continue;
                Vector3 p = d.transform.position;
                if (Mathf.Abs(p.y - originPos.y) > MaxCollectVerticalDeltaMeters) continue;
                float dx = p.x - originPos.x;
                float dz = p.z - originPos.z;
                if (dx * dx + dz * dz <= rSq)
                    count++;
            }
            return count;
        }

        public bool TryCollectNearest(
            Vector3 heroPos,
            Transform collectorTransform,
            GameSession session,
            Action<string> onToast = null,
            float maxRadiusMeters = WorldLootDropRules.DefaultInteractRadiusMeters)
        {
            if (float.IsNaN(maxRadiusMeters) || maxRadiusMeters <= 0f)
                return false;

            if (EnablePlayModeInteractVacuum && Application.isPlaying && collectorTransform != null)
            {
                return CollectAllInRadius(heroPos, collectorTransform, session, onToast, maxRadiusMeters, priorityDrop: null) > 0;
            }

            var nearest = FindNearestCollectible(heroPos, maxRadiusMeters);
            if (nearest == null) return false;
            return TryCollectSingle(nearest, session, collectorTransform, onToast);
        }

        public bool TryCollect(
            WorldLootDrop3D drop,
            GameSession session,
            Transform collectorTransform,
            Action<string> onToast = null)
        {
            if (drop == null || !drop.CanCollect || !drop.gameObject.activeInHierarchy || session == null || session.Inventory == null)
                return false;

            if (EnablePlayModeInteractVacuum && Application.isPlaying && collectorTransform != null)
            {
                return CollectAllInRadius(
                    collectorTransform.position,
                    collectorTransform,
                    session,
                    onToast,
                    DefaultVacuumRadiusMeters,
                    priorityDrop: drop) > 0;
            }

            return TryCollectSingle(drop, session, collectorTransform, onToast);
        }

        /// <summary>
        /// Coleta todos os drops elegíveis (pilhas de SOB + itens 3D) dentro do raio especificado (padrão 3,2 m)
        /// ao redor de <paramref name="originPos"/> em uma única ação, priorizando <paramref name="priorityDrop"/>,
        /// moedas SOB (nunca bloqueadas por bolsa cheia) e os itens mais próximos.
        /// Itens que não couberem na mochila permanecem intactos no chão e geram no máximo 1 toast por ação.
        /// </summary>
        public int CollectAllInRadius(
            Vector3 originPos,
            Transform collectorTransform,
            GameSession session,
            Action<string> onToast = null,
            float radiusMeters = DefaultVacuumRadiusMeters,
            WorldLootDrop3D priorityDrop = null)
        {
            if (session == null || session.Inventory == null)
                return 0;

            PruneNulls();
            _vacuumCandidates.Clear();
            _vacuumCandidateDistSq.Clear();

            if (priorityDrop != null && priorityDrop.CanCollect && priorityDrop.gameObject.activeInHierarchy)
            {
                _vacuumCandidates.Add(priorityDrop);
                _vacuumCandidateDistSq.Add(-1f);
            }

            if (!float.IsNaN(radiusMeters) && radiusMeters > 0f)
            {
                float rSq = radiusMeters * radiusMeters;
                for (int i = 0; i < _drops.Count; i++)
                {
                    var d = _drops[i];
                    if (d == null || d == priorityDrop || !d.CanCollect || !d.gameObject.activeInHierarchy) continue;
                    Vector3 p = d.transform.position;
                    if (Mathf.Abs(p.y - originPos.y) > MaxCollectVerticalDeltaMeters) continue;
                    float dx = p.x - originPos.x;
                    float dz = p.z - originPos.z;
                    float dSq = dx * dx + dz * dz;
                    if (dSq <= rSq)
                    {
                        _vacuumCandidates.Add(d);
                        _vacuumCandidateDistSq.Add(dSq);
                    }
                }
            }

            if (_vacuumCandidates.Count == 0)
                return 0;

            // Ordenação estável por inserção (lista pequena): priorityDrop -> SOB -> distância crescente
            for (int i = 1; i < _vacuumCandidates.Count; i++)
            {
                var keyDrop = _vacuumCandidates[i];
                float keyDist = _vacuumCandidateDistSq[i];
                int j = i - 1;
                while (j >= 0 && ShouldPrecedeInVacuum(keyDrop, keyDist, _vacuumCandidates[j], _vacuumCandidateDistSq[j], priorityDrop))
                {
                    _vacuumCandidates[j + 1] = _vacuumCandidates[j];
                    _vacuumCandidateDistSq[j + 1] = _vacuumCandidateDistSq[j];
                    j--;
                }
                _vacuumCandidates[j + 1] = keyDrop;
                _vacuumCandidateDistSq[j + 1] = keyDist;
            }

            int collectedCount = 0;
            int totalSobCollected = 0;
            int itemsCollected = 0;
            string firstRejectMsg = null;
            List<LootFeedEntry> feedEntries = Application.isPlaying ? new List<LootFeedEntry>(_vacuumCandidates.Count) : null;
            Vector3 basePopupPos = (collectorTransform != null ? collectorTransform.position : originPos) + Vector3.up * 2.15f;
            int noticeIndex = 0;
            int extraItemsSuppressed = 0;

            for (int i = 0; i < _vacuumCandidates.Count; i++)
            {
                var d = _vacuumCandidates[i];
                if (d == null || !d.CanCollect) continue;

                if (TryCollectCore(d, session, collectorTransform, out int sobAdded, out string rejectMsg, out LootFeedEntry feedEntry))
                {
                    collectedCount++;
                    if (sobAdded > 0)
                    {
                        totalSobCollected += sobAdded;
                    }
                    else
                    {
                        itemsCollected++;
                        if (Application.isPlaying)
                        {
                            if (noticeIndex < 4)
                            {
                                string qtyLabel = d.Quantity > 1 ? $"×{d.Quantity} " : "";
                                FloatingDamageNumberSystem.SpawnDiscreetNotice(
                                    basePopupPos + Vector3.up * (noticeIndex * 0.28f),
                                    $"+{qtyLabel}{d.DisplayName}");
                                noticeIndex++;
                            }
                            else
                            {
                                extraItemsSuppressed++;
                            }
                        }
                    }

                    if (feedEntries != null && feedEntry != null)
                        feedEntries.Add(feedEntry);
                }
                else if (firstRejectMsg == null && !string.IsNullOrEmpty(rejectMsg))
                {
                    firstRejectMsg = rejectMsg;
                }
            }

            _vacuumCandidates.Clear();
            _vacuumCandidateDistSq.Clear();

            if (collectedCount > 0)
            {
                session.NotifyStateChanged();

                if (totalSobCollected > 0)
                {
                    if (Application.isPlaying)
                    {
                        FloatingDamageNumberSystem.SpawnDiscreetNotice(
                            basePopupPos + Vector3.up * (noticeIndex * 0.28f),
                            $"+{totalSobCollected:N0} SOB");
                        noticeIndex++;
                    }
                }

                if (itemsCollected > 0)
                {
                    if (Application.isPlaying && extraItemsSuppressed > 0)
                    {
                        string moreTxt = LocalizationCatalog.T(
                            $"+{extraItemsSuppressed} itens coletados",
                            $"+{extraItemsSuppressed} more items collected",
                            session.ActiveLanguage);
                        FloatingDamageNumberSystem.SpawnDiscreetNotice(
                            basePopupPos + Vector3.up * (noticeIndex * 0.28f),
                            moreTxt);
                    }
                }

                if (feedEntries != null && feedEntries.Count > 0)
                    LootFeedOverlay.Present(feedEntries);
            }

            if (!string.IsNullOrEmpty(firstRejectMsg))
                onToast?.Invoke(firstRejectMsg);

            return collectedCount;
        }

        /// <summary>Coleta estritamente um único drop (usado por clique direto, auto-magnet SOB e testes unitários).</summary>
        public bool TryCollectSingle(
            WorldLootDrop3D drop,
            GameSession session,
            Transform collectorTransform,
            Action<string> onToast = null)
        {
            if (drop == null || !drop.CanCollect || session == null || session.Inventory == null)
                return false;

            Vector3 popupPos = (collectorTransform != null ? collectorTransform.position : drop.transform.position) + Vector3.up * 2.15f;
            if (!TryCollectCore(drop, session, collectorTransform, out int sobAdded, out string rejectMsg, out LootFeedEntry feedEntry))
            {
                if (!string.IsNullOrEmpty(rejectMsg))
                    onToast?.Invoke(rejectMsg);
                return false;
            }

            session.NotifyStateChanged();
            if (sobAdded > 0)
            {
                if (Application.isPlaying)
                    FloatingDamageNumberSystem.SpawnDiscreetNotice(popupPos, $"+{sobAdded:N0} SOB");
            }
            else
            {
                if (Application.isPlaying)
                {
                    string qtyLabel = drop.Quantity > 1 ? $"×{drop.Quantity} " : "";
                    FloatingDamageNumberSystem.SpawnDiscreetNotice(popupPos, $"+{qtyLabel}{drop.DisplayName}");
                }
            }

            if (Application.isPlaying && feedEntry != null)
                LootFeedOverlay.Present(new List<LootFeedEntry>(1) { feedEntry });

            return true;
        }

        private static bool ShouldPrecedeInVacuum(
            WorldLootDrop3D candidate,
            float candidateDistSq,
            WorldLootDrop3D existing,
            float existingDistSq,
            WorldLootDrop3D priorityDrop)
        {
            if (candidate == priorityDrop) return true;
            if (existing == priorityDrop) return false;
            bool candSob = candidate.Kind == WorldLootKind.SobCoins;
            bool existSob = existing.Kind == WorldLootKind.SobCoins;
            if (candSob != existSob) return candSob;
            return candidateDistSq < existingDistSq;
        }

        private bool TryCollectCore(
            WorldLootDrop3D drop,
            GameSession session,
            Transform collectorTransform,
            out int sobAdded,
            out string rejectMsg,
            out LootFeedEntry feedEntry)
        {
            sobAdded = 0;
            rejectMsg = null;
            feedEntry = null;

            if (drop == null || !drop.CanCollect || session == null || session.Inventory == null)
                return false;

            if (drop.Kind == WorldLootKind.SobCoins)
            {
                sobAdded = drop.SobAmount;
                session.Inventory.Gold += drop.SobAmount;
                if (Application.isPlaying)
                    feedEntry = LootFeedFactory.Sovereigns(drop.SobAmount);

                _drops.Remove(drop);
                drop.BeginCollectFlight(collectorTransform);
                return true;
            }

            // Item 3D no chão
            bool added = session.Inventory.TryAddItemWithReason(drop.ItemId, drop.Quantity, out InventoryRejectReason rejectReason);
            if (!added)
            {
                if (rejectReason == InventoryRejectReason.WeightExceeded)
                {
                    rejectMsg = LocalizationCatalog.T(
                        $"Peso máximo excedido! {drop.DisplayName} permaneceu no chão.",
                        $"Max weight exceeded! {drop.DisplayName} remained on the ground.",
                        session.ActiveLanguage);
                }
                else if (rejectReason == InventoryRejectReason.InvalidItem)
                {
                    Debug.LogWarning($"[WorldLootDropManager] ItemId inválido no drop do chão: '{drop.ItemId}' ({drop.DisplayName}).");
                    rejectMsg = LocalizationCatalog.T(
                        $"Item desconhecido ({drop.ItemId}) não pôde ser coletado.",
                        $"Unknown item ({drop.ItemId}) could not be collected.",
                        session.ActiveLanguage);
                }
                else
                {
                    rejectMsg = LocalizationCatalog.T(
                        $"Inventário cheio! {drop.DisplayName} permaneceu no chão.",
                        $"Inventory full! {drop.DisplayName} remained on the ground.",
                        session.ActiveLanguage);
                }
                return false;
            }

            var collectedDef = ItemCatalog.Get(drop.ItemId);
            if (collectedDef != null && IsGatherableQuestItem(collectedDef))
            {
                bool isMining = IsMiningResourceItem(collectedDef);
                session.NotifyWorldResourceGathered(isMining, drop.Quantity, fireStateChanged: false);
            }

            if (Application.isPlaying)
                feedEntry = LootFeedFactory.FromItem(drop.ItemId, drop.Quantity, drop.RarityTier);

            _drops.Remove(drop);
            drop.BeginCollectFlight(collectorTransform);
            return true;
        }

        private static bool IsGatherableQuestItem(ItemDefinition def)
        {
            if (def == null) return false;
            if (def.Category == ItemCategory.Ore || def.Category == ItemCategory.Crop || def.Category == ItemCategory.AnimalProduct)
                return true;
            string id = def.Id ?? string.Empty;
            return id.StartsWith("ore_", StringComparison.OrdinalIgnoreCase)
                || id.StartsWith("res_", StringComparison.OrdinalIgnoreCase)
                || id.StartsWith("crop_", StringComparison.OrdinalIgnoreCase);
        }

        private static bool IsMiningResourceItem(ItemDefinition def)
        {
            if (def == null) return false;
            if (def.Category == ItemCategory.Ore) return true;
            string id = def.Id ?? string.Empty;
            return id.StartsWith("ore_", StringComparison.OrdinalIgnoreCase)
                || id.StartsWith("res_mineral", StringComparison.OrdinalIgnoreCase)
                || id.StartsWith("res_metal", StringComparison.OrdinalIgnoreCase);
        }

        public void ClearAllDrops()
        {
            for (int i = 0; i < _drops.Count; i++)
            {
                var d = _drops[i];
                if (d == null) continue;
                if (Application.isPlaying) Destroy(d.gameObject);
                else DestroyImmediate(d.gameObject);
            }
            _drops.Clear();
            ClearLateralPromptCache();
        }

        private void RegisterDrop(WorldLootDrop3D drop)
        {
            if (drop == null) return;
            _drops.Add(drop);
            InteractableVisualGuard.VerifyRuntime(drop.gameObject, "WorldLootDrop3D");

            // Limite de segurança por cena (recicla o drop mais antigo se passar de 96)
            while (_drops.Count > MaxActiveDropsPerScene)
            {
                var oldest = _drops[0];
                _drops.RemoveAt(0);
                if (oldest != null)
                {
                    if (Application.isPlaying) Destroy(oldest.gameObject);
                    else DestroyImmediate(oldest.gameObject);
                }
            }
        }

        private Vector3 ResolveGroundedDropPoint(
            Vector3 origin,
            float offsetX,
            float offsetZ,
            Func<Vector3, float, float> groundYSampler,
            Func<Vector3, bool> walkableCheck)
        {
            Vector3 candidate = new Vector3(origin.x + offsetX, origin.y, origin.z + offsetZ);

            // Se o ponto espalhado cair fora do piso caminhável, aproxima em direção à origem do monstro
            if (walkableCheck != null && !walkableCheck(candidate))
            {
                bool found = false;
                for (int step = 1; step <= 4; step++)
                {
                    float frac = 1f - step * 0.22f;
                    Vector3 shrunk = new Vector3(origin.x + offsetX * frac, origin.y, origin.z + offsetZ * frac);
                    if (walkableCheck(shrunk))
                    {
                        candidate = shrunk;
                        found = true;
                        break;
                    }
                }
                if (!found) candidate = origin;
            }

            if (groundYSampler != null)
            {
                candidate.y = groundYSampler(candidate, origin.y);
                return candidate;
            }

            // Fallback físico universal por raycast no chão
            Vector3 rayOrigin = new Vector3(candidate.x, origin.y + 4.5f, candidate.z);
            if (Physics.Raycast(rayOrigin, Vector3.down, out RaycastHit hit, 14f, SolidWorldPropColliders.GroundPickLayerMask, QueryTriggerInteraction.Ignore))
                candidate.y = hit.point.y;
            else
                candidate.y = origin.y;

            return candidate;
        }

        private void PruneNulls()
        {
            for (int i = _drops.Count - 1; i >= 0; i--)
                if (_drops[i] == null) _drops.RemoveAt(i);
        }
    }
}
