using System;
using System.Collections.Generic;
using PlanetDiscover.Core;
using PlanetDiscover.Core.Combat;
using PlanetDiscover.Core.Items;
using UnityEngine;
using UnityEngine.UI;

namespace PlanetDiscover.Presentation.UI
{
    public enum HeroEffectKind
    {
        Potion = 0,
        Buff = 1,
        Food = 2,
        Debuff = 3
    }

    public sealed class HeroActiveEffectViewData
    {
        public string Key;
        public HeroEffectKind Kind;
        public string Title;
        public string Summary;
        public string IconResourcePath;
        public StatusEffectType StatusType;
        public float RemainingSeconds;
        public float TotalSeconds;
        public string ActiveDurationLabel;
        public Color Accent;

        public string FormatBadgeTimer()
        {
            if (RemainingSeconds > 0f)
            {
                int sec = Mathf.CeilToInt(RemainingSeconds);
                if (sec >= 3600) return $"{sec / 3600}h";
                if (sec >= 60) return $"{sec / 60:00}:{sec % 60:00}";
                return $"{sec}s";
            }
            return "";
        }

        public string FormatDetailedTimer()
        {
            if (RemainingSeconds > 0f)
            {
                int sec = Mathf.CeilToInt(RemainingSeconds);
                if (sec >= 3600)
                {
                    int h = sec / 3600;
                    int m = (sec % 3600) / 60;
                    return m > 0 ? $"Restante: {h}h {m:00}m" : $"Restante: {h}h";
                }
                if (sec >= 60)
                {
                    int m = sec / 60;
                    int s = sec % 60;
                    return $"Restante: {m:00}:{s:00}";
                }
                return $"Restante: {sec}s";
            }
            return !string.IsNullOrEmpty(ActiveDurationLabel) ? ActiveDurationLabel : "Ativo";
        }
    }

    /// <summary>
    /// Bandeja de efeitos ativos do jogador (Poções em uso, Buffs, Comidas e Debuffs)
    /// ancorada diretamente à direita do cartão de identidade/vida do herói no canto superior esquerdo.
    /// - Linha 1: Poções (dourado/esmeralda/mana) + Buffs (ciano) + Comidas (ouro)
    /// - Linha 2: Debuffs (carmesim com pulso de alerta <= 3s)
    /// - Se só houver debuffs (ou só buffs/poções), compacta na Linha 1 sem buraco vazio.
    /// - Hover em qualquer ícone mostra tooltip cósmico com nome, efeito e tempo restante.
    /// </summary>
    public sealed class HeroStatusEffectsTray : MonoBehaviour
    {
        public const float SlotSize = 44f;
        public const float SlotGap = CosmicTheme.Space8;
        public const int MaxPerRow = 5;
        public const float InstantPotionPulseSeconds = 4.0f;
        public const string InvulnerableEffectKey = "system:invulnerable";
        public const string InvulnerableIconResourcePath = "Textures/UI/SpaceCombat/Icons/icon_orbit_posture_protect";

        private sealed class RecentInstantPotion
        {
            public string UnitId;
            public string ItemId;
            public string DisplayName;
            public string Summary;
            public string IconPath;
            public Color Accent;
            public float RemainingSeconds;
            public float TotalSeconds;
        }

        private sealed class EffectSlotUi
        {
            public GameObject Root;
            public RectTransform Rt;
            public CosmicNeonGraphic Aura;
            public RawImage AnuSocketArt;
            public Image FrameBg;
            public Outline FrameOutline;
            public RawImage Icon;
            public Image SweepOverlay;
            public Image KindPip;
            public GameObject TimerBgGo;
            public Text TimerText;
            public HeroActiveEffectViewData Data;
        }

        private RectTransform _rootRt;
        private Canvas _canvas;
        private Font _font;
        private RectTransform _conduitTop;
        private RectTransform _conduitMid;
        private readonly List<RectTransform> _posLinksH = new List<RectTransform>(MaxPerRow);
        private readonly List<RectTransform> _negLinksH = new List<RectTransform>(MaxPerRow);
        private readonly List<EffectSlotUi> _positiveSlots = new List<EffectSlotUi>(MaxPerRow);
        private readonly List<EffectSlotUi> _negativeSlots = new List<EffectSlotUi>(MaxPerRow);
        private readonly List<HeroActiveEffectViewData> _positiveItems = new List<HeroActiveEffectViewData>(MaxPerRow);
        private readonly List<HeroActiveEffectViewData> _negativeItems = new List<HeroActiveEffectViewData>(MaxPerRow);
        private readonly List<RecentInstantPotion> _recentInstantPotions = new List<RecentInstantPotion>(4);

        private RectTransform _tooltipRt;
        private CosmicNeonGraphic _tooltipAura;
        private Text _tooltipTitle;
        private Text _tooltipBody;
        private Text _tooltipTime;
        private string _lastHeroUnitId;
        private CombatUnitState _lastHero;
        private List<ActiveStatusEffect> _lastExtraStatuses;
        private bool _lastInvulnState;

        private static readonly Dictionary<string, Texture2D> TextureCache = new Dictionary<string, Texture2D>(StringComparer.OrdinalIgnoreCase);

        public RectTransform Root => _rootRt;
        public int ActiveEffectCount => _positiveItems.Count + _negativeItems.Count;
        public int PositiveEffectCount => _positiveItems.Count;
        public int NegativeEffectCount => _negativeItems.Count;
        public IReadOnlyList<HeroActiveEffectViewData> ActivePositiveEffects => _positiveItems;
        public IReadOnlyList<HeroActiveEffectViewData> ActiveNegativeEffects => _negativeItems;

        public static HeroStatusEffectsTray Build(Transform canvasRoot, Font font = null, string name = "HeroStatusEffectsTray")
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(HeroStatusEffectsTray));
            go.transform.SetParent(canvasRoot, false);
            var tray = go.GetComponent<HeroStatusEffectsTray>();
            tray.Initialize(canvasRoot, font);
            return tray;
        }

        public void Initialize(Transform canvasRoot, Font font = null)
        {
            if (_rootRt != null) return;
            _font = PlanetDiscover.Presentation.Party.PartyUiKit.BodyFont ?? font ?? Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            _canvas = canvasRoot != null ? canvasRoot.GetComponentInParent<Canvas>() : null;

            _rootRt = (RectTransform)transform;
            _rootRt.anchorMin = _rootRt.anchorMax = new Vector2(0f, 1f);
            _rootRt.pivot = new Vector2(0f, 1f);
            _rootRt.sizeDelta = new Vector2(MaxPerRow * (SlotSize + SlotGap), SlotSize * 2f + SlotGap);

            // Condutos verticais ANU (unem o Cartão do Herói -> Slot 0 -> Linha 2 pelo eixo ConduitSpineX = 22px)
            _conduitTop = HudTopLeftLayout.CreateAnuConduitVertical(_rootRt, "AnuConduitTop", HudTopLeftLayout.ConduitSpineX, 9f, 16f, 20f);
            _conduitTop.gameObject.SetActive(false);
            _conduitMid = HudTopLeftLayout.CreateAnuConduitVertical(_rootRt, "AnuConduitMid", HudTopLeftLayout.ConduitSpineX, -(SlotSize - 5f), 16f, SlotGap + 10f);
            _conduitMid.gameObject.SetActive(false);

            for (int i = 0; i < MaxPerRow - 1; i++)
            {
                _posLinksH.Add(CreateHorizontalLink($"AnuPosLink_{i}"));
                _negLinksH.Add(CreateHorizontalLink($"AnuNegLink_{i}"));
            }

            for (int i = 0; i < MaxPerRow; i++)
                _positiveSlots.Add(CreateSlot($"HeroPosEffect_{i}"));
            for (int i = 0; i < MaxPerRow; i++)
                _negativeSlots.Add(CreateSlot($"HeroNegEffect_{i}"));

            BuildTooltip();

            ConsumableAndFoodRules.MedicalItemUsed -= HandleMedicalItemUsed;
            ConsumableAndFoodRules.MedicalItemUsed += HandleMedicalItemUsed;
            InvulnerabilityGuard.Changed -= HandleInvulnerabilityChanged;
            InvulnerabilityGuard.Changed += HandleInvulnerabilityChanged;

            // Buffs logo ABAIXO do cartão do herói, alinhados à esquerda com ele.
            SetAnchorPosition(HudTopLeftLayout.Margin, -HudTopLeftLayout.BuffTrayTop);
            if (InvulnerabilityGuard.IsInvulnerable)
                Refresh(_lastHero, _lastExtraStatuses);
        }

        private RectTransform CreateHorizontalLink(string name)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(RawImage));
            go.transform.SetParent(_rootRt, false);
            var rt = (RectTransform)go.transform;
            rt.anchorMin = rt.anchorMax = new Vector2(0f, 1f);
            rt.pivot = new Vector2(0f, 0.5f);
            rt.sizeDelta = new Vector2(SlotGap + 8f, 9f);
            var raw = go.GetComponent<RawImage>();
            raw.texture = HudTopLeftLayout.AnuConduitHorizontalTexture;
            raw.color = raw.texture != null ? Color.white : new Color(HudTopLeftLayout.AnuGold.r, HudTopLeftLayout.AnuGold.g, HudTopLeftLayout.AnuGold.b, 0.75f);
            raw.raycastTarget = false;
            go.SetActive(false);
            return rt;
        }

        private void OnDestroy()
        {
            ConsumableAndFoodRules.MedicalItemUsed -= HandleMedicalItemUsed;
            InvulnerabilityGuard.Changed -= HandleInvulnerabilityChanged;
        }

        /// <summary>Altura (com espaço) ocupada abaixo do ponto de ancoragem; 0 sem efeitos.</summary>
        public float ReservedHeight { get; private set; }

        private bool _publishLayout = true;

        /// <summary>Desliga a publicação em HudTopLeftLayout (bandejas que não ficam sob o cartão do herói).</summary>
        public void SetPublishLayout(bool publish) { _publishLayout = publish; }

        public void SetAnchorPosition(float x, float y)
        {
            if (_rootRt == null) return;
            _rootRt.anchoredPosition = new Vector2(x, y);
        }

        private void HandleMedicalItemUsed(CombatUnitState target, string itemId, string displayName)
        {
            if (target == null || string.IsNullOrEmpty(itemId)) return;
            if (!string.IsNullOrEmpty(_lastHeroUnitId) && !string.Equals(target.UnitId, _lastHeroUnitId, StringComparison.Ordinal))
                return;

            // Se a poção já criou um ActivePotionBuff real (ex.: Poção de Vida T1..T6), não precisa duplicar no buffer instantâneo.
            if (target.ActivePotionBuffs != null &&
                target.ActivePotionBuffs.Exists(b => b != null && string.Equals(b.PotionId, itemId, StringComparison.OrdinalIgnoreCase) && b.RemainingSeconds > 0f))
                return;

            var def = ItemCatalog.Get(itemId);
            string summary = def != null && !string.IsNullOrEmpty(def.Description) ? def.Description : "Poção utilizada";
            string iconPath = def != null ? def.GetThumbnailResourcePath() : null;
            Color accent = itemId.IndexOf("mana", StringComparison.OrdinalIgnoreCase) >= 0
                ? CosmicTheme.Mana
                : (itemId.IndexOf("heal", StringComparison.OrdinalIgnoreCase) >= 0
                    ? CosmicTheme.Hex(0x38E89E)
                    : CosmicTheme.Gold);

            _recentInstantPotions.RemoveAll(r => string.Equals(r.ItemId, itemId, StringComparison.OrdinalIgnoreCase));
            _recentInstantPotions.Add(new RecentInstantPotion
            {
                UnitId = target.UnitId ?? "",
                ItemId = itemId,
                DisplayName = !string.IsNullOrEmpty(displayName) ? displayName : (def != null ? def.Name : itemId),
                Summary = summary,
                IconPath = iconPath,
                Accent = accent,
                RemainingSeconds = InstantPotionPulseSeconds,
                TotalSeconds = InstantPotionPulseSeconds
            });
        }

        private void HandleInvulnerabilityChanged(bool _)
        {
            if (this == null || _rootRt == null) return;
            _liveCountdownRefreshAccum = 0f;
            Refresh(_lastHero, _lastExtraStatuses);
        }

        public void Refresh(CombatUnitState hero, List<ActiveStatusEffect> extraStatuses = null)
        {
            _lastHero = hero;
            _lastExtraStatuses = extraStatuses;
            _lastHeroUnitId = hero != null ? (hero.UnitId ?? "") : "";
            _lastInvulnState = InvulnerabilityGuard.IsInvulnerable;

            CollectEffects(hero, extraStatuses, _recentInstantPotions, _positiveItems, _negativeItems);
            ApplyVisuals();
        }

        private float _liveCountdownRefreshAccum;

        private void Update()
        {
            float dt = Time.unscaledDeltaTime;
            bool instantChanged = false;
            for (int i = _recentInstantPotions.Count - 1; i >= 0; i--)
            {
                _recentInstantPotions[i].RemainingSeconds -= dt;
                if (_recentInstantPotions[i].RemainingSeconds <= 0f)
                {
                    _recentInstantPotions.RemoveAt(i);
                    instantChanged = true;
                }
            }
            bool invulnStateChanged = InvulnerabilityGuard.IsInvulnerable != _lastInvulnState;
            if (invulnStateChanged || (instantChanged && _lastHero != null))
            {
                _liveCountdownRefreshAccum = 0f;
                Refresh(_lastHero, _lastExtraStatuses);
            }
            else if (_positiveItems.Count > 0 || _negativeItems.Count > 0)
            {
                _liveCountdownRefreshAccum += dt;
                if (_liveCountdownRefreshAccum >= 0.25f)
                {
                    _liveCountdownRefreshAccum = 0f;
                    Refresh(_lastHero, _lastExtraStatuses);
                }
            }

            AnimateUrgentDebuffs();
            UpdateHoverTooltip();
        }

        /// <summary>Coleta pura dos efeitos ativos (Poções, Buffs, Comidas e Debuffs) para o HUD e testes EditMode.</summary>
        public static void CollectEffects(
            CombatUnitState hero,
            List<ActiveStatusEffect> extraStatuses,
            IReadOnlyList<HeroActiveEffectViewData> _,
            List<HeroActiveEffectViewData> outPositive,
            List<HeroActiveEffectViewData> outNegative)
        {
            CollectEffectsInternal(hero, extraStatuses, null, outPositive, outNegative);
        }

        private static void CollectEffects(
            CombatUnitState hero,
            List<ActiveStatusEffect> extraStatuses,
            List<RecentInstantPotion> recentInstant,
            List<HeroActiveEffectViewData> outPositive,
            List<HeroActiveEffectViewData> outNegative)
        {
            CollectEffectsInternal(hero, extraStatuses, recentInstant, outPositive, outNegative);
        }

        private static void CollectEffectsInternal(
            CombatUnitState hero,
            List<ActiveStatusEffect> extraStatuses,
            List<RecentInstantPotion> recentInstant,
            List<HeroActiveEffectViewData> outPositive,
            List<HeroActiveEffectViewData> outNegative)
        {
            outPositive.Clear();
            outNegative.Clear();

            // 0. Invulnerabilidade global (tutorial, cutscene de vídeo ou diálogo inicial) — sempre no Slot 0
            AppendInvulnerableEffect(outPositive);
            if (hero == null) return;

            var seenPotionIds = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            // 1. Poções ativas (cura contínua T1..T6 e todas as 15 poções de buff / elixires)
            if (hero.ActivePotionBuffs != null)
            {
                for (int i = 0; i < hero.ActivePotionBuffs.Count; i++)
                {
                    var pb = hero.ActivePotionBuffs[i];
                    if (pb == null || pb.RemainingSeconds <= 0f) continue;
                    string pid = pb.PotionId ?? "";
                    seenPotionIds.Add(pid);
                    var def = ItemCatalog.Get(pid);
                    string summary = pb.BuildCompactSummary();
                    if (string.IsNullOrEmpty(summary) && def != null) summary = def.Description;
                    Color accent = pb.Category == PotionBuffCategory.VitalityRegen
                        ? CosmicTheme.Hex(0x38E89E)
                        : ((pb.Category == PotionBuffCategory.ManaRegen || pb.Category == PotionBuffCategory.OffensiveMagical)
                            ? CosmicTheme.Mana
                            : CosmicTheme.Gold);

                    outPositive.Add(new HeroActiveEffectViewData
                    {
                        Key = "pot:" + pid,
                        Kind = HeroEffectKind.Potion,
                        Title = !string.IsNullOrEmpty(pb.Name) ? pb.Name : (def != null ? def.Name : "Poção"),
                        Summary = summary,
                        IconResourcePath = def != null ? def.GetThumbnailResourcePath() : $"Textures/UI/Items/{pid}",
                        RemainingSeconds = pb.RemainingSeconds,
                        TotalSeconds = pb.TotalSeconds > 0f ? pb.TotalSeconds : pb.RemainingSeconds,
                        Accent = accent
                    });
                }
            }

            // 1b. Poções instantâneas recém-usadas (MP, CT, cura instantânea) — pulso visual 4s
            if (recentInstant != null)
            {
                for (int i = 0; i < recentInstant.Count; i++)
                {
                    var r = recentInstant[i];
                    if (r == null || r.RemainingSeconds <= 0f) continue;
                    if (!string.IsNullOrEmpty(r.UnitId) && !string.Equals(r.UnitId, hero.UnitId ?? "", StringComparison.Ordinal))
                        continue;
                    if (seenPotionIds.Contains(r.ItemId)) continue;
                    seenPotionIds.Add(r.ItemId);

                    outPositive.Add(new HeroActiveEffectViewData
                    {
                        Key = "pot:" + r.ItemId,
                        Kind = HeroEffectKind.Potion,
                        Title = r.DisplayName,
                        Summary = r.Summary,
                        IconResourcePath = r.IconPath,
                        RemainingSeconds = r.RemainingSeconds,
                        TotalSeconds = r.TotalSeconds,
                        Accent = r.Accent
                    });
                }
            }

            // 2. Status Effects (Buffs + Debuffs de hero.Statuses e de extraStatuses da Arena 360°)
            var seenStatuses = new HashSet<StatusEffectType>();
            AppendStatuses(hero.Statuses, seenStatuses, outPositive, outNegative);
            AppendStatuses(extraStatuses, seenStatuses, outPositive, outNegative);

            // 3. Buffs de Comida e Bebidas ativos (100% controlados por tempo real)
            if (hero.ActiveFoodBuffs != null)
            {
                for (int i = 0; i < hero.ActiveFoodBuffs.Count; i++)
                {
                    var fb = hero.ActiveFoodBuffs[i];
                    if (fb == null || fb.RemainingSeconds <= 0f) continue;
                    var def = ItemCatalog.Get(fb.FoodId);
                    bool isDrink = fb.IsDrink || (def != null && def.IsDrink);
                    string summary = fb.BuildCompactSummary();
                    if (string.IsNullOrEmpty(summary) && def != null) summary = def.Description;
                    if (string.IsNullOrEmpty(summary)) summary = isDrink ? "Buff de bebida ativo" : "Buff de culinária ativo";
                    outPositive.Add(new HeroActiveEffectViewData
                    {
                        Key = (isDrink ? "drink:" : "food:") + fb.FoodId,
                        Kind = HeroEffectKind.Food,
                        Title = !string.IsNullOrEmpty(fb.Name) ? fb.Name : (def != null ? def.Name : (isDrink ? "Bebida" : "Refeição")),
                        Summary = summary,
                        IconResourcePath = def != null ? def.GetThumbnailResourcePath() : $"Textures/UI/Items/{fb.FoodId}",
                        RemainingSeconds = fb.RemainingSeconds,
                        TotalSeconds = fb.TotalSeconds > 0f ? fb.TotalSeconds : fb.RemainingSeconds,
                        Accent = isDrink ? new Color(0.22f, 0.90f, 1.00f, 1f) : CosmicTheme.Gold
                    });
                }
            }

            // 4. Estado Fisiológico de Hidratação (Escudo de Hidratação ou Alerta de Desidratação)
            var hydState = DrinkAndHydrationSystem.GetHydrationState(hero);
            if (hydState == HydrationStateTier.ShieldedHydrated)
            {
                int redPct = Mathf.RoundToInt(hero.HydrationDrainReduction * 100f);
                float shieldSec = Mathf.Max(60f, hero.HydrationShieldHours * 3600f);
                outPositive.Add(new HeroActiveEffectViewData
                {
                    Key = "hydration:shield",
                    Kind = HeroEffectKind.Buff,
                    Title = "Escudo de Hidratação",
                    Summary = $"-{redPct}% drenagem de Sede ({hero.HydrationShieldHours:0.#}h) · +1 VEL e +4% Acerto.",
                    IconResourcePath = "Textures/UI/Items/drink_purified_water",
                    RemainingSeconds = shieldSec,
                    TotalSeconds = DrinkAndHydrationSystem.MaxHydrationShieldHours * 3600f,
                    Accent = new Color(0.20f, 0.92f, 1.00f, 1f)
                });
            }
            else if (hydState == HydrationStateTier.Dehydrated || hydState == HydrationStateTier.SevereDehydration)
            {
                bool severe = hydState == HydrationStateTier.SevereDehydration;
                outNegative.Add(new HeroActiveEffectViewData
                {
                    Key = "hydration:thirsty",
                    Kind = HeroEffectKind.Debuff,
                    Title = severe ? "Desidratação Crítica" : "Com Sede",
                    Summary = DrinkAndHydrationSystem.GetHydrationStateLabel(hydState, english: false),
                    IconResourcePath = "Textures/UI/Items/drink_purified_water",
                    Accent = severe ? new Color(1.00f, 0.24f, 0.28f, 1f) : new Color(1.00f, 0.62f, 0.24f, 1f)
                });
            }

            // 5. Ressonância Irmã de Conjunto de Armadura (quando >= 2 peças do mesmo conjunto estão ativas)
            var setRes = ArmorSetEvaluator.EvaluateSiblingResonance(hero);
            if (setRes != null && setRes.HasSiblingLink)
            {
                var allSets = ArmorSetEvaluator.EvaluateAllSets(hero);
                var domSet = allSets.Find(s => string.Equals(s.SetId, setRes.DominantSetId, StringComparison.OrdinalIgnoreCase));
                if (domSet != null && domSet.TwoPieceActive)
                {
                    string armorIconPath = "Textures/UI/StatusEffects/status_01_protect";
                    var chestDef = !string.IsNullOrEmpty(hero.EquippedArmorId) ? ItemCatalog.Get(hero.EquippedArmorId) : null;
                    if (chestDef != null)
                        armorIconPath = chestDef.GetThumbnailResourcePath();

                    var parts = new List<string>(3);
                    if (domSet.TwoPieceActive && domSet.TwoPiece != null) parts.Add($"(2p) {domSet.TwoPiece.SummaryPt}");
                    if (domSet.ThreePieceActive && domSet.ThreePiece != null) parts.Add($"(3p) {domSet.ThreePiece.SummaryPt}");
                    if (domSet.FivePieceActive && domSet.FivePiece != null) parts.Add($"(5p) {domSet.FivePiece.SummaryPt}");

                    bool fullGlow = setRes.AllEquippedArmorSameSet || setRes.IsFullFivePieceSet;
                    outPositive.Add(new HeroActiveEffectViewData
                    {
                        Key = "armorset:" + domSet.SetId,
                        Kind = HeroEffectKind.Buff,
                        Title = fullGlow
                            ? $"✦ {domSet.SetName} ({domSet.EquippedPieces}/{domSet.TotalPieces} · Irmãos)"
                            : $"{domSet.SetName} ({domSet.EquippedPieces}/{domSet.TotalPieces})",
                        Summary = string.Join("\n", parts),
                        IconResourcePath = armorIconPath,
                        RemainingSeconds = 0f,
                        TotalSeconds = 0f,
                        Accent = CosmicTheme.Hex((int)(fullGlow ? setRes.Palette.GlowHex : setRes.Palette.PrimaryHex))
                    });
                }
            }
        }

        private static void AppendInvulnerableEffect(List<HeroActiveEffectViewData> outPositive)
        {
            if (outPositive == null || !InvulnerabilityGuard.IsInvulnerable) return;
            for (int i = 0; i < outPositive.Count; i++)
            {
                if (outPositive[i] != null && string.Equals(outPositive[i].Key, InvulnerableEffectKey, StringComparison.Ordinal))
                    return;
            }

            GameLanguage lang = LocalizationCatalog.ActiveLanguage;
            bool fromTutorial = InvulnerabilityGuard.HasActiveReason(InvulnerabilityReason.Tutorial)
                || InvulnerabilityGuard.HasActiveReason(InvulnerabilityReason.IntroDialogue);
            bool fromVideo = InvulnerabilityGuard.HasActiveReason(InvulnerabilityReason.VideoCutscene);

            outPositive.Add(new HeroActiveEffectViewData
            {
                Key = InvulnerableEffectKey,
                Kind = HeroEffectKind.Buff,
                Title = LocalizationCatalog.GetInvulnerableBadgeLabel(lang),
                Summary = LocalizationCatalog.GetInvulnerableTooltip(lang, fromTutorial, fromVideo),
                IconResourcePath = InvulnerableIconResourcePath,
                RemainingSeconds = 0f,
                TotalSeconds = 0f,
                ActiveDurationLabel = LocalizationCatalog.GetInvulnerableActiveDurationLabel(lang),
                Accent = new Color(0.96f, 0.80f, 0.34f, 1f)
            });
        }

        private static void AppendStatuses(
            List<ActiveStatusEffect> list,
            HashSet<StatusEffectType> seen,
            List<HeroActiveEffectViewData> outPositive,
            List<HeroActiveEffectViewData> outNegative)
        {
            if (list == null) return;
            for (int i = 0; i < list.Count; i++)
            {
                var st = list[i];
                if (st == null || st.Type == StatusEffectType.None || st.RemainingSeconds <= 0f) continue;
                if (!seen.Add(st.Type)) continue;

                bool isDebuff = PotionBuffSystem.IsDebuff(st.Type);
                var entry = new HeroActiveEffectViewData
                {
                    Key = "st:" + st.Type,
                    Kind = isDebuff ? HeroEffectKind.Debuff : HeroEffectKind.Buff,
                    Title = GetStatusDisplayName(st.Type),
                    Summary = GetStatusDescription(st.Type),
                    IconResourcePath = ResolveStatusIconResourcePath(st.Type, isDebuff),
                    StatusType = st.Type,
                    RemainingSeconds = st.RemainingSeconds,
                    TotalSeconds = 0f,
                    Accent = StatusEffectIconCatalog.IsMapped(st.Type) ? StatusEffectIconCatalog.RimColor(st.Type) : (isDebuff ? CosmicTheme.Life : CosmicTheme.Cyan)
                };

                if (isDebuff) outNegative.Add(entry);
                else outPositive.Add(entry);
            }
        }

        private void ApplyVisuals()
        {
            bool hasPos = _positiveItems.Count > 0;
            bool hasNeg = _negativeItems.Count > 0;

            float posRowY = 0f;
            float negRowY = hasPos ? -(SlotSize + SlotGap) : 0f;

            BindRow(_positiveSlots, _positiveItems, _posLinksH, posRowY);
            BindRow(_negativeSlots, _negativeItems, _negLinksH, negRowY);

            // Conecta o eixo vertical ANU (ConduitSpineX = 22px) do Cartão do Herói ao Slot 0 e entre Linha 1 -> Linha 2
            bool anyActive = hasPos || hasNeg;
            if (_conduitTop != null && _conduitTop.gameObject.activeSelf != anyActive)
                _conduitTop.gameObject.SetActive(anyActive);
            bool bothRows = hasPos && hasNeg;
            if (_conduitMid != null && _conduitMid.gameObject.activeSelf != bothRows)
                _conduitMid.gameObject.SetActive(bothRows);

            // Reserva a altura ocupada para a lista de aliados descer junto (sem sobreposição).
            int rows = (hasPos ? 1 : 0) + (hasNeg ? 1 : 0);
            ReservedHeight = rows == 0 ? 0f : rows * SlotSize + (rows - 1) * SlotGap + HudTopLeftLayout.StackGap;
            if (_publishLayout) HudTopLeftLayout.SetBuffTrayReserved(ReservedHeight);

            if (!hasPos && !hasNeg && _tooltipRt != null && _tooltipRt.gameObject.activeSelf)
                _tooltipRt.gameObject.SetActive(false);
        }

        private void BindRow(List<EffectSlotUi> slots, List<HeroActiveEffectViewData> items, List<RectTransform> linksH, float rowY)
        {
            int count = Mathf.Min(slots.Count, items.Count);
            for (int l = 0; l < linksH.Count; l++)
            {
                bool showLink = (l + 1) < count;
                var linkRt = linksH[l];
                if (linkRt.gameObject.activeSelf != showLink) linkRt.gameObject.SetActive(showLink);
                if (showLink)
                    linkRt.anchoredPosition = new Vector2((l + 1) * (SlotSize + SlotGap) - SlotGap - 4f, rowY - SlotSize * 0.5f);
            }

            for (int i = 0; i < slots.Count; i++)
            {
                var ui = slots[i];
                if (i >= items.Count)
                {
                    ui.Data = null;
                    if (ui.Root.activeSelf) ui.Root.SetActive(false);
                    continue;
                }

                var d = items[i];
                ui.Data = d;
                if (!ui.Root.activeSelf) ui.Root.SetActive(true);
                ui.Rt.anchoredPosition = new Vector2(i * (SlotSize + SlotGap), rowY);

                Texture2D tex = LoadEffectTexture(d);
                ui.Icon.texture = tex;
                ui.Icon.color = tex != null ? Color.white : new Color(d.Accent.r, d.Accent.g, d.Accent.b, 0.85f);

                bool isDebuff = d.Kind == HeroEffectKind.Debuff;
                bool hasAnuSocket = ui.AnuSocketArt != null && ui.AnuSocketArt.texture != null;
                if (hasAnuSocket)
                {
                    ui.AnuSocketArt.color = isDebuff
                        ? new Color(1.00f, 0.62f, 0.64f, 1f)
                        : Color.white;
                    ui.FrameBg.color = new Color(0f, 0f, 0f, 0f);
                    ui.FrameOutline.enabled = false;
                }
                else
                {
                    ui.FrameBg.color = isDebuff
                        ? new Color(0.16f, 0.03f, 0.06f, 0.90f)
                        : (d.Kind == HeroEffectKind.Potion
                            ? new Color(0.05f, 0.12f, 0.10f, 0.90f)
                            : new Color(0.04f, 0.08f, 0.16f, 0.90f));
                    ui.FrameOutline.enabled = true;
                    ui.FrameOutline.effectColor = CosmicTheme.WithAlpha(d.Accent, 0.90f);
                }
                if (ui.KindPip != null)
                {
                    ui.KindPip.gameObject.SetActive(!hasAnuSocket || isDebuff);
                    ui.KindPip.color = d.Accent;
                }

                if (ui.SweepOverlay != null)
                {
                    if (d.TotalSeconds > 0.1f && d.RemainingSeconds > 0f)
                    {
                        float elapsed = 1f - Mathf.Clamp01(d.RemainingSeconds / d.TotalSeconds);
                        ui.SweepOverlay.fillAmount = elapsed;
                    }
                    else
                    {
                        ui.SweepOverlay.fillAmount = 0f;
                    }
                }

                string timerTxt = d.FormatBadgeTimer();
                bool hasTimer = !string.IsNullOrEmpty(timerTxt);
                if (ui.TimerBgGo != null && ui.TimerBgGo.activeSelf != hasTimer)
                    ui.TimerBgGo.SetActive(hasTimer);
                if (ui.TimerText.text != timerTxt) ui.TimerText.text = timerTxt;
                ui.TimerText.color = isDebuff
                    ? new Color(1f, 0.76f, 0.78f)
                    : (d.Kind == HeroEffectKind.Food ? HudTopLeftLayout.AnuGoldBright : new Color(0.76f, 0.96f, 1f));
            }
        }

        private void AnimateUrgentDebuffs()
        {
            if (HudUiKit.CheapMotion) return;
            float pulse = 0.55f + 0.45f * Mathf.Sin(Time.unscaledTime * 8f);
            for (int i = 0; i < _negativeSlots.Count; i++)
            {
                var ui = _negativeSlots[i];
                if (ui == null || !ui.Root.activeSelf || ui.Data == null) continue;
                bool urgent = ui.Data.RemainingSeconds > 0f && ui.Data.RemainingSeconds <= 3.5f;
                if (ui.AnuSocketArt != null && ui.AnuSocketArt.texture != null)
                    ui.AnuSocketArt.color = urgent
                        ? Color.Lerp(new Color(1f, 0.46f, 0.48f, 1f), Color.white, pulse * 0.55f)
                        : new Color(1f, 0.62f, 0.64f, 1f);
                else
                    ui.FrameOutline.effectColor = CosmicTheme.WithAlpha(CosmicTheme.Life, urgent ? pulse : 0.90f);
            }
        }

        private void UpdateHoverTooltip()
        {
            if (_tooltipRt == null) return;
            var mouse = UnityEngine.InputSystem.Mouse.current;
            if (mouse == null) return;
            Vector2 mp = mouse.position.ReadValue();
            Camera cam = (_canvas == null || _canvas.renderMode == RenderMode.ScreenSpaceOverlay) ? null : _canvas.worldCamera;

            EffectSlotUi hovered = FindHoveredSlot(_positiveSlots, mp, cam) ?? FindHoveredSlot(_negativeSlots, mp, cam);
            if (hovered == null || hovered.Data == null)
            {
                if (_tooltipRt.gameObject.activeSelf) _tooltipRt.gameObject.SetActive(false);
                return;
            }

            var d = hovered.Data;
            _tooltipTitle.text = d.Title;
            _tooltipTitle.color = d.Accent;
            _tooltipBody.text = !string.IsNullOrEmpty(d.Summary) ? d.Summary : "";
            _tooltipBody.gameObject.SetActive(!string.IsNullOrEmpty(d.Summary));
            _tooltipTime.text = d.FormatDetailedTimer();

            _tooltipRt.anchoredPosition = new Vector2(
                hovered.Rt.anchoredPosition.x,
                hovered.Rt.anchoredPosition.y - SlotSize - CosmicTheme.Space8);
            _rootRt.SetAsLastSibling();   // o tooltip desce sobre a lista de aliados: precisa ficar por cima
            _tooltipRt.SetAsLastSibling();
            if (!_tooltipRt.gameObject.activeSelf) _tooltipRt.gameObject.SetActive(true);
        }

        private static EffectSlotUi FindHoveredSlot(List<EffectSlotUi> slots, Vector2 mp, Camera cam)
        {
            for (int i = 0; i < slots.Count; i++)
            {
                var s = slots[i];
                if (s == null || !s.Root.activeSelf || s.Data == null) continue;
                if (RectTransformUtility.RectangleContainsScreenPoint(s.Rt, mp, cam))
                    return s;
            }
            return null;
        }

        private EffectSlotUi CreateSlot(string name)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image));
            go.transform.SetParent(_rootRt, false);
            var rt = (RectTransform)go.transform;
            rt.anchorMin = rt.anchorMax = new Vector2(0f, 1f);
            rt.pivot = new Vector2(0f, 1f);
            rt.sizeDelta = new Vector2(SlotSize, SlotSize);

            var socketTex = HudTopLeftLayout.AnuBuffSocketTexture;
            bool hasSocket = socketTex != null;

            var bg = go.GetComponent<Image>();
            bg.color = hasSocket ? new Color(0f, 0f, 0f, 0f) : new Color(0.04f, 0.07f, 0.14f, 0.90f);
            bg.raycastTarget = false;

            var outline = go.AddComponent<Outline>();
            outline.effectColor = CosmicTheme.WithAlpha(HudTopLeftLayout.AnuGold, 0.85f);
            outline.effectDistance = new Vector2(1.2f, -1.2f);
            outline.enabled = !hasSocket;

            CosmicNeonGraphic aura = null;
            if (!hasSocket)
            {
                aura = CosmicTheme.AddNeonBehind(go.transform, CosmicNeonStyle.Tile, "Aura");
                if (aura != null) { aura.Radius = 7f; aura.GlowPad = 7f; }
            }

            RawImage socketArt = null;
            if (hasSocket)
            {
                var sockGo = new GameObject("AnuSocketArt", typeof(RectTransform), typeof(RawImage));
                sockGo.transform.SetParent(go.transform, false);
                var sockRt = (RectTransform)sockGo.transform;
                sockRt.anchorMin = Vector2.zero;
                sockRt.anchorMax = Vector2.one;
                sockRt.offsetMin = Vector2.zero;
                sockRt.offsetMax = Vector2.zero;
                socketArt = sockGo.GetComponent<RawImage>();
                socketArt.texture = socketTex;
                socketArt.color = Color.white;
                socketArt.raycastTarget = false;
            }

            var iconGo = new GameObject("Icon", typeof(RectTransform), typeof(RawImage));
            iconGo.transform.SetParent(go.transform, false);
            var irt = (RectTransform)iconGo.transform;
            irt.anchorMin = Vector2.zero;
            irt.anchorMax = Vector2.one;
            irt.offsetMin = new Vector2(7f, 9f);
            irt.offsetMax = new Vector2(-7f, -7f);
            var icon = iconGo.GetComponent<RawImage>();
            icon.raycastTarget = false;

            var sweepGo = new GameObject("Sweep", typeof(RectTransform), typeof(Image));
            sweepGo.transform.SetParent(go.transform, false);
            var srt = (RectTransform)sweepGo.transform;
            srt.anchorMin = Vector2.zero;
            srt.anchorMax = Vector2.one;
            srt.offsetMin = new Vector2(6f, 6f);
            srt.offsetMax = new Vector2(-6f, -6f);
            var sweep = sweepGo.GetComponent<Image>();
            sweep.sprite = HudUiKit.WhiteSprite;
            sweep.type = Image.Type.Filled;
            sweep.fillMethod = Image.FillMethod.Radial360;
            sweep.fillOrigin = (int)Image.Origin360.Top;
            sweep.fillClockwise = true;
            sweep.fillAmount = 0f;
            sweep.color = new Color(0.01f, 0.02f, 0.05f, 0.56f);
            sweep.raycastTarget = false;

            // Indicador discreto de categoria (usado principalmente em debuffs ou fallback sem soquete ANU)
            var pipGo = new GameObject("KindPip", typeof(RectTransform), typeof(Image));
            pipGo.transform.SetParent(go.transform, false);
            var prt = (RectTransform)pipGo.transform;
            prt.anchorMin = prt.anchorMax = new Vector2(0f, 1f);
            prt.pivot = new Vector2(0f, 1f);
            prt.anchoredPosition = new Vector2(6f, -6f);
            prt.sizeDelta = new Vector2(5f, 5f);
            var pip = pipGo.GetComponent<Image>();
            pip.color = CosmicTheme.Cyan;
            pip.raycastTarget = false;

            // Pílula limpa de tempo encaixada na base interna do soquete ANU (suporta contagem MM:SS ao vivo)
            var timerBgGo = new GameObject("TimerBg", typeof(RectTransform), typeof(Image));
            timerBgGo.transform.SetParent(go.transform, false);
            var tbrt = (RectTransform)timerBgGo.transform;
            tbrt.anchorMin = new Vector2(0f, 0f);
            tbrt.anchorMax = new Vector2(1f, 0f);
            tbrt.pivot = new Vector2(0.5f, 0f);
            tbrt.anchoredPosition = new Vector2(0f, 3f);
            tbrt.sizeDelta = new Vector2(-4f, 13f);
            var tbImg = timerBgGo.GetComponent<Image>();
            tbImg.color = new Color(0.02f, 0.04f, 0.08f, 0.90f);
            tbImg.raycastTarget = false;

            var tGo = new GameObject("TimerTxt", typeof(RectTransform));
            tGo.transform.SetParent(timerBgGo.transform, false);
            var trt = (RectTransform)tGo.transform;
            trt.anchorMin = Vector2.zero;
            trt.anchorMax = Vector2.one;
            trt.offsetMin = Vector2.zero;
            trt.offsetMax = Vector2.zero;
            var timerText = tGo.AddComponent<Text>();
            timerText.font = _font;
            timerText.fontSize = 9;
            timerText.resizeTextForBestFit = true;
            timerText.resizeTextMinSize = 7;
            timerText.resizeTextMaxSize = 9;
            timerText.fontStyle = FontStyle.Bold;
            timerText.alignment = TextAnchor.MiddleCenter;
            timerText.color = Color.white;
            timerText.raycastTarget = false;
            var sh = tGo.AddComponent<Shadow>();
            sh.effectColor = new Color(0f, 0f, 0f, 0.94f);
            sh.effectDistance = new Vector2(1f, -1f);

            go.SetActive(false);
            return new EffectSlotUi
            {
                Root = go,
                Rt = rt,
                Aura = aura,
                AnuSocketArt = socketArt,
                FrameBg = bg,
                FrameOutline = outline,
                Icon = icon,
                SweepOverlay = sweep,
                KindPip = pip,
                TimerBgGo = timerBgGo,
                TimerText = timerText
            };
        }

        private void BuildTooltip()
        {
            var go = new GameObject("HeroEffectTooltip", typeof(RectTransform), typeof(Image));
            go.transform.SetParent(_rootRt, false);
            _tooltipRt = (RectTransform)go.transform;
            _tooltipRt.anchorMin = _tooltipRt.anchorMax = new Vector2(0f, 1f);
            _tooltipRt.pivot = new Vector2(0f, 1f);
            _tooltipRt.sizeDelta = new Vector2(256f, 64f);
            var bg = go.GetComponent<Image>();
            bg.color = new Color(0.03f, 0.05f, 0.11f, 0.94f);
            bg.raycastTarget = false;

            _tooltipAura = CosmicTheme.AddNeonBehind(go.transform, CosmicNeonStyle.Card, "TipAura");
            if (_tooltipAura != null) _tooltipAura.Radius = 7f;

            var vlg = go.AddComponent<VerticalLayoutGroup>();
            vlg.padding = new RectOffset(12, 12, 8, 8);
            vlg.spacing = 4f;
            vlg.childAlignment = TextAnchor.UpperLeft;
            vlg.childControlWidth = true;
            vlg.childControlHeight = true;
            vlg.childForceExpandWidth = true;
            vlg.childForceExpandHeight = false;

            var fit = go.AddComponent<ContentSizeFitter>();
            fit.horizontalFit = ContentSizeFitter.FitMode.Unconstrained;
            fit.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

            _tooltipTitle = CreateTooltipLabel(go.transform, "Title", 13, FontStyle.Bold, CosmicTheme.Gold);
            _tooltipBody = CreateTooltipLabel(go.transform, "Body", 11, FontStyle.Normal, CosmicTheme.TextBody);
            _tooltipTime = CreateTooltipLabel(go.transform, "Time", 10, FontStyle.Bold, CosmicTheme.Cyan);
            go.SetActive(false);
        }

        private Text CreateTooltipLabel(Transform parent, string name, int size, FontStyle style, Color col)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            var t = go.AddComponent<Text>();
            t.font = _font;
            t.fontSize = size;
            t.fontStyle = style;
            t.color = col;
            t.alignment = TextAnchor.UpperLeft;
            t.horizontalOverflow = HorizontalWrapMode.Wrap;
            t.verticalOverflow = VerticalWrapMode.Overflow;
            t.raycastTarget = false;
            return t;
        }

        public static Texture2D LoadEffectTexture(HeroActiveEffectViewData d)
        {
            if (d == null) return null;
            if (!string.IsNullOrEmpty(d.IconResourcePath))
            {
                var t = LoadCachedTexture(d.IconResourcePath);
                if (t != null) return t;
            }
            if (d.StatusType != StatusEffectType.None)
            {
                bool isDebuff = d.Kind == HeroEffectKind.Debuff;
                string fallback = ResolveStatusFallbackResourcePath(d.StatusType, isDebuff);
                if (!string.IsNullOrEmpty(fallback))
                    return LoadCachedTexture(fallback);
            }
            return null;
        }

        private static Texture2D LoadCachedTexture(string path)
        {
            if (string.IsNullOrEmpty(path)) return null;
            if (TextureCache.TryGetValue(path, out var cached) && cached != null) return cached;
            var loaded = Resources.Load<Texture2D>(path);
            if (loaded != null) TextureCache[path] = loaded;
            return loaded;
        }

        /// <summary>Ícone oficial do efeito (catálogo único, o mesmo da fileira sobre a cabeça); sem catálogo cai na arte antiga.</summary>
        public static string ResolveStatusIconResourcePath(StatusEffectType type, bool isDebuff)
        {
            string official = StatusEffectIconCatalog.ResourcePath(type);
            if (!string.IsNullOrEmpty(official)) return official;
            if (isDebuff)
                return $"Textures/VFX/Debuffs/sigil_{type.ToString().ToLowerInvariant()}";

            return ResolveStatusArtPath(type);
        }

        private static string ResolveStatusFallbackResourcePath(StatusEffectType type, bool isDebuff)
        {
            return isDebuff ? ResolveStatusArtPath(type) : $"Textures/VFX/Debuffs/sigil_{type.ToString().ToLowerInvariant()}";
        }

        private static string ResolveStatusArtPath(StatusEffectType type)
        {
            switch (type)
            {
                case StatusEffectType.Protect:
                case StatusEffectType.Shield: return "Textures/UI/StatusEffects/status_01_protect";
                case StatusEffectType.Shell: return "Textures/UI/StatusEffects/status_02_shell";
                case StatusEffectType.Haste: return "Textures/UI/StatusEffects/status_03_haste";
                case StatusEffectType.Regen: return "Textures/UI/StatusEffects/status_04_regen";
                case StatusEffectType.Reraise: return "Textures/UI/StatusEffects/status_05_reraise";
                case StatusEffectType.Reflect: return "Textures/UI/StatusEffects/status_06_reflect";
                case StatusEffectType.Float: return "Textures/UI/StatusEffects/status_07_float";
                case StatusEffectType.Invisible: return "Textures/UI/StatusEffects/status_08_invisible";
                case StatusEffectType.Faith: return "Textures/UI/StatusEffects/status_09_faith_up";
                case StatusEffectType.Poison: return "Textures/UI/StatusEffects/status_10_poison";
                case StatusEffectType.Blind: return "Textures/UI/StatusEffects/status_11_blind";
                case StatusEffectType.Silence: return "Textures/UI/StatusEffects/status_12_silence";
                case StatusEffectType.Slow: return "Textures/UI/StatusEffects/status_13_slow";
                case StatusEffectType.Stop: return "Textures/UI/StatusEffects/status_14_stop";
                case StatusEffectType.Immobilize: return "Textures/UI/StatusEffects/status_15_immobilize";
                case StatusEffectType.Disable: return "Textures/UI/StatusEffects/status_16_disable";
                case StatusEffectType.Sleep: return "Textures/UI/StatusEffects/status_17_sleep";
                case StatusEffectType.Petrify: return "Textures/UI/StatusEffects/status_18_petrify";
                case StatusEffectType.Confuse: return "Textures/UI/StatusEffects/status_19_confuse";
                case StatusEffectType.Berserk: return "Textures/UI/StatusEffects/status_20_berserk";
                case StatusEffectType.Charm: return "Textures/UI/StatusEffects/status_21_charm";
                case StatusEffectType.Doom: return "Textures/UI/StatusEffects/status_22_doom";
                case StatusEffectType.Toad: return "Textures/UI/StatusEffects/status_23_toad";
                case StatusEffectType.Undead: return "Textures/UI/StatusEffects/status_24_undead";
                case StatusEffectType.Atheist: return "Textures/UI/StatusEffects/status_25_atheist";
                default: return $"Textures/VFX/Debuffs/sigil_{type.ToString().ToLowerInvariant()}";
            }
        }

        public static string GetStatusDisplayName(StatusEffectType type)
        {
            switch (type)
            {
                case StatusEffectType.Protect: return "Campo Físico";
                case StatusEffectType.Shell: return "Campo Arcano";
                case StatusEffectType.Shield: return "Escudo Protetor";
                case StatusEffectType.Haste: return "Aceleração";
                case StatusEffectType.Regen: return "Nanoregeneração";
                case StatusEffectType.Reraise: return "Backup Vital";
                case StatusEffectType.Reflect: return "Espelho de Fase";
                case StatusEffectType.Float: return "Antigravidade";
                case StatusEffectType.Invisible: return "Camuflagem";
                case StatusEffectType.Faith: return "Super-Sintonia";
                case StatusEffectType.Burn: return "Queimadura";
                case StatusEffectType.Poison: return "Radiação";
                case StatusEffectType.Slow: return "Desaceleração";
                case StatusEffectType.Stun: return "Atordoamento";
                case StatusEffectType.Blind: return "Cegueira Óptica";
                case StatusEffectType.Silence: return "Silêncio";
                case StatusEffectType.Sleep: return "Hibernação";
                case StatusEffectType.Immobilize: return "Imobilizado";
                case StatusEffectType.Disable: return "Travamento Motor";
                case StatusEffectType.Stop: return "Estase";
                case StatusEffectType.Petrify: return "Cristalização";
                case StatusEffectType.Confuse: return "Confusão";
                case StatusEffectType.Berserk: return "Fúria Neural";
                case StatusEffectType.Charm: return "Sedução Neural";
                case StatusEffectType.Doom: return "Sentença";
                case StatusEffectType.Toad: return "Mutação";
                case StatusEffectType.Undead: return "Necro-Vírus";
                case StatusEffectType.Atheist: return "Corte de Sinal";
                default: return type.ToString();
            }
        }

        public static string GetStatusDescription(StatusEffectType type)
        {
            switch (type)
            {
                case StatusEffectType.Protect: return "Reduz em 33% o dano físico recebido.";
                case StatusEffectType.Shell: return "Reduz em 33% o dano mágico recebido.";
                case StatusEffectType.Shield: return "Absorve parte do dano recebido.";
                case StatusEffectType.Haste: return "Aumenta a velocidade de ação e recarga.";
                case StatusEffectType.Regen: return "Recupera vida continuamente ao longo do tempo.";
                case StatusEffectType.Reraise: return "Revive automaticamente ao cair a 0 HP.";
                case StatusEffectType.Reflect: return "Rebate o próximo feitiço inimigo.";
                case StatusEffectType.Float: return "Flutua acima do solo, imune a efeitos terrestres.";
                case StatusEffectType.Invisible: return "Oculto à visão inimiga; próximo golpe com bônus.";
                case StatusEffectType.Faith: return "Potencializa dano mágico e curas.";
                case StatusEffectType.Burn: return "Sofre dano de fogo contínuo.";
                case StatusEffectType.Poison: return "Sofre dano contínuo de veneno/radiação.";
                case StatusEffectType.Slow: return "Reduz a velocidade de movimento e ataque.";
                case StatusEffectType.Stun: return "Atordoado; impedido de agir temporariamente.";
                case StatusEffectType.Blind: return "Reduz drasticamente a precisão dos ataques físicos.";
                case StatusEffectType.Silence: return "Impede o uso de habilidades e magias.";
                case StatusEffectType.Sleep: return "Adormecido até receber dano físico.";
                case StatusEffectType.Immobilize: return "Preso ao chão; não consegue se mover.";
                case StatusEffectType.Disable: return "Impedido de atacar ou usar habilidades.";
                case StatusEffectType.Stop: return "Tempo congelado: sem movimento nem ações.";
                case StatusEffectType.Petrify: return "Cristalizado em estátua inativa.";
                case StatusEffectType.Confuse: return "Age de forma desorientada.";
                case StatusEffectType.Berserk: return "Ataque elevado, porém fora de controle.";
                case StatusEffectType.Charm: return "Sob influência inimiga.";
                case StatusEffectType.Doom: return "Contagem regressiva fatal.";
                case StatusEffectType.Toad: return "Transformado; habilidades bloqueadas.";
                case StatusEffectType.Undead: return "Efeitos de cura causam dano.";
                case StatusEffectType.Atheist: return "Anula bônus mágicos e de sintonia.";
                default: return "Efeito ativo.";
            }
        }
    }
}
