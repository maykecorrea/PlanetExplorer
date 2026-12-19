using System;
using System.Collections.Generic;
using PlanetDiscover.Core;
using PlanetDiscover.Core.Combat;
using PlanetDiscover.Core.Items;
using PlanetDiscover.Presentation.Audio;
using PlanetDiscover.Presentation.Input;
using PlanetDiscover.Presentation.Party;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.UIElements;

namespace PlanetDiscover.Presentation.UI
{
    public enum PotionAlertStatus
    {
        Activated = 0,
        AlreadyActive = 1,
        Unavailable = 2
    }

    /// <summary>
    /// Dados estruturados do Modal Alert AAA de Poções (Ativada com Sucesso / Já Está Ativa / Indisponível).
    /// Mantido em classe pura para testes unitários EditMode e formatação PT-BR/EN.
    /// </summary>
    public sealed class PotionActivationAlertPayload
    {
        public PotionAlertStatus Status;
        public string ItemId;
        public string PotionName;
        public string HeroName;
        public string Kicker;
        public string StatusSealText;
        public string Title;
        public string Message;
        public string CategoryBadge;
        public string TimerOrDurationLine;
        public string EffectSummaryLine;
        public string StockOrProtectionLine;
        public string ActionButtonLabel;
        public string KeyHintLabel;
        public int RemainingQuantity;
        public float RemainingSeconds;
        public PotionBuffCategory Category;
        public Color AccentColor;
    }

    /// <summary>
    /// Modal Alert Cósmico AAA para ativação e proteção contra duplicata de Poções no Inventário:
    /// - Ao dar duplo-clique (2×) em qualquer poção no inventário (ou clicar em "Utilizar"):
    ///   1) Se a poção (ou mesma categoria) NÃO estiver ativa e for aplicada: exibe o modal de
    ///      <b>POÇÃO ATIVADA</b> com ícone real da poção em medalhão orbital, resumo dos bônus,
    ///      duração e estoque restante;
    ///   2) Se a poção (ou mesma categoria) JÁ ESTIVER ATIVA no herói: bloqueia sem consumir e
    ///      abre o modal <b>ALERTA: POÇÃO JÁ ESTÁ ATIVA!</b> com cronômetro em tempo real e selo
    ///      de proteção de estoque;
    ///   3) Se não puder ser usada (ex.: HP/MP/CT já no máximo ou herói caído): exibe aviso claro
    ///      sem consumir nenhuma unidade.
    /// - SortingOrder 9988 (sempre acima de <see cref="SplitCharacterModalPanel"/> e <see cref="SaveLoadAlertModal"/>).
    /// - Aparece e desaparece automaticamente após 2,0s com fade suave; [ESC] ou clique fecha imediatamente sem vazar para a Ficha atrás.
    /// </summary>
    public sealed class PotionActivationAlertModal : MonoBehaviour
    {
        public const int ModalSortingOrder = 9988;
        public const string StyleSheetResource = "UI/PotionActivationAlertModal";
        public const float AutoDismissDurationSeconds = 2.0f;

        private const float CloseAnimationDuration = 0.28f;
        private const float EntryBurstDuration = 1.15f;
        private const int BurstStreakCount = 18;
        private const int OrbEmberCount = 32;
        private const int StarFlareCount = 14;

        private enum ParticleKind
        {
            BurstStreak = 0,
            OrbEmber = 1,
            StarFlare = 2
        }

        private sealed class ParticleNode
        {
            public ParticleKind Kind;
            public VisualElement El;
            public float BaseAngle;
            public float StartRx;
            public float StartRy;
            public float Travel;
            public float RiseSpeed;
            public float DriftAmp;
            public float DriftFreq;
            public float PhaseOffset;
            public float CycleSpeed;
            public float SpinSpeed;
            public float BaseAlpha;
            public int ColorSlot;
        }

        private static PotionActivationAlertModal _instance;

        private GameObject _docGo;
        private UIDocument _document;
        private PanelSettings _panelSettings;
        private StyleSheet _sheet;

        private Texture2D _successFrameTex;
        private Texture2D _errorFrameTex;
        private Texture2D _successCrestTex;
        private Texture2D _errorCrestTex;
        private Texture2D _successAuraTex;
        private Texture2D _errorAuraTex;
        private Texture2D _particleOrbTex;
        private Texture2D _particleStarTex;
        private Texture2D _particleStreakTex;

        private VisualElement _scrim;
        private VisualElement _vfxLayer;
        private VisualElement _nebulaPrimary;
        private VisualElement _nebulaSecondary;
        private VisualElement _particleField;
        private VisualElement _window;
        private VisualElement _frameArt;
        private VisualElement _medallionAura;
        private VisualElement _medallionRing;
        private VisualElement _potionIcon;
        private Label _statusSealLabel;
        private Label _titleLabel;
        private Label _potionNameLabel;
        private Label _messageLabel;
        private VisualElement _telemetryBox;
        private Label _catPillLabel;
        private Label _timerPillLabel;
        private Label _effectLineLabel;
        private Label _stockLineLabel;
        private VisualElement _timerBarFill;

        private readonly List<ParticleNode> _particles = new List<ParticleNode>(BurstStreakCount + OrbEmberCount + StarFlareCount);

        private PotionActivationAlertPayload _activePayload;
        private ActivePotionBuff _trackedLiveBuff;
        private ActiveFoodBuff _trackedLiveFoodBuff;
        private Action _onDismissed;
        private bool _built;
        private bool _isOpen;
        private bool _isClosing;
        private float _closeTimer;
        private float _autoDismissDuration = AutoDismissDurationSeconds;
        private float _autoDismissTimer;
        private int _openedFrame = -1;

        private IVisualElementScheduledItem _vfxTicker;
        private float _vfxTime;

        public bool IsOpen => _isOpen;
        public bool IsVisibleOrClosing => _isOpen || _isClosing;
        public PotionActivationAlertPayload ActivePayload => _activePayload;

        /// <summary>Instância ativa para inspeção em runtime ou testes EditMode.</summary>
        public static PotionActivationAlertModal ActiveInstance => _instance;

        /// <summary>True enquanto o Modal Alert de Poção estiver ativamente aberto (não bloqueia durante o fade-out).</summary>
        public static bool IsAnyOpen => _instance != null && _instance.IsOpen;

        /// <summary>Frame em que o último modal de poção foi dispensado (bloqueia vazamento de ESC).</summary>
        public static int LastDismissedFrame { get; private set; } = -999;

        // =========================================================================
        // CONSTRUTORES DE PAYLOAD (PT-BR / EN)
        // =========================================================================

        public static PotionActivationAlertPayload BuildActivatedPayload(
            ItemDefinition def,
            CombatUnitState unit,
            ActivePotionBuff activeBuff,
            string rawMessage,
            int remainingQty,
            bool? portugueseOverride = null)
        {
            bool pt = portugueseOverride ?? LocalizationCatalog.IsPortuguese(GameSettingsManager.CurrentLanguage);
            string itemId = def != null ? def.Id : (activeBuff != null ? activeBuff.PotionId : string.Empty);
            string potionName = def != null ? def.Name : (activeBuff != null ? activeBuff.Name : (pt ? "Poção" : "Potion"));
            string heroName = unit != null ? unit.DisplayNameWithStars : (pt ? "Herói" : "Hero");
            var cat = activeBuff != null ? activeBuff.Category : PotionBuffSystem.ResolvePotionCategory(itemId);

            string durationText;
            if (activeBuff != null && activeBuff.RemainingSeconds > 0f)
            {
                string timeStr = FormatDurationCompact(Mathf.Max(activeBuff.TotalSeconds, activeBuff.RemainingSeconds));
                durationText = pt ? $"◆  Duração: {timeStr}" : $"◆  Duration: {timeStr}";
            }
            else
            {
                durationText = pt ? "✦  Efeito Instantâneo Aplicado" : "✦  Instant Effect Applied";
            }

            string compactSummary = activeBuff != null ? activeBuff.BuildCompactSummary() : string.Empty;
            if (string.IsNullOrWhiteSpace(compactSummary) && def != null)
                compactSummary = def.Description;
            if (string.IsNullOrWhiteSpace(compactSummary))
                compactSummary = rawMessage ?? string.Empty;

            string msg = pt
                ? $"Efeito aplicado em {heroName}"
                : $"Effect applied to {heroName}";

            string stockLine = remainingQty > 0
                ? (pt ? $"Restam ×{remainingQty} na mochila  ·  Herói: {heroName}" : $"×{remainingQty} remaining in bag  ·  Hero: {heroName}")
                : (pt ? $"Última unidade utilizada  ·  Herói: {heroName}" : $"Last unit consumed  ·  Hero: {heroName}");

            return new PotionActivationAlertPayload
            {
                Status = PotionAlertStatus.Activated,
                ItemId = itemId,
                PotionName = potionName,
                HeroName = heroName,
                Category = cat,
                AccentColor = ResolveCategoryAccentColor(cat, PotionAlertStatus.Activated),
                Kicker = string.Empty,
                StatusSealText = pt ? "✦ ATIVA" : "✦ ACTIVE",
                Title = pt ? "POÇÃO ATIVADA" : "POTION ACTIVATED",
                Message = msg,
                CategoryBadge = FormatCategoryLabel(cat, pt),
                TimerOrDurationLine = durationText,
                EffectSummaryLine = !string.IsNullOrWhiteSpace(compactSummary) ? $"✦  {compactSummary}" : string.Empty,
                StockOrProtectionLine = stockLine,
                ActionButtonLabel = string.Empty,
                KeyHintLabel = string.Empty,
                RemainingQuantity = Mathf.Max(0, remainingQty),
                RemainingSeconds = activeBuff != null ? Mathf.Max(0f, activeBuff.RemainingSeconds) : 0f
            };
        }

        public static PotionActivationAlertPayload BuildAlreadyActivePayload(
            ItemDefinition def,
            CombatUnitState unit,
            ActivePotionBuff existingBuff,
            int remainingQty,
            bool? portugueseOverride = null)
        {
            bool pt = portugueseOverride ?? LocalizationCatalog.IsPortuguese(GameSettingsManager.CurrentLanguage);
            string itemId = def != null ? def.Id : (existingBuff != null ? existingBuff.PotionId : string.Empty);
            string potionName = def != null ? def.Name : (existingBuff != null ? existingBuff.Name : (pt ? "Poção" : "Potion"));
            string activeName = existingBuff != null && !string.IsNullOrWhiteSpace(existingBuff.Name) ? existingBuff.Name : potionName;
            string heroName = unit != null ? unit.DisplayNameWithStars : (pt ? "Herói" : "Hero");
            var cat = existingBuff != null ? existingBuff.Category : PotionBuffSystem.ResolvePotionCategory(itemId);
            int secs = existingBuff != null ? Math.Max(1, (int)Math.Ceiling(existingBuff.RemainingSeconds)) : 1;

            bool sameExactPotion = existingBuff != null
                && !string.IsNullOrEmpty(itemId)
                && string.Equals(existingBuff.PotionId, itemId, StringComparison.OrdinalIgnoreCase);

            string msg = sameExactPotion
                ? (pt
                    ? $"{heroName} já está sob este efeito. Aguarde o término."
                    : $"{heroName} is already under this effect. Wait until it expires.")
                : (pt
                    ? $"{heroName} já possui efeito ativo desta categoria ({activeName})."
                    : $"{heroName} already has an active effect of this category ({activeName}).");

            string effectSummary = existingBuff != null ? existingBuff.BuildCompactSummary() : string.Empty;
            string effectLine = !string.IsNullOrWhiteSpace(effectSummary)
                ? (pt ? $"Efeito em vigor: {effectSummary}" : $"Active effect: {effectSummary}")
                : (pt ? $"Efeito em vigor: {activeName}" : $"Active effect: {activeName}");

            string stockLine = pt
                ? $"✓ Nenhuma unidade consumida  ·  Estoque: ×{Mathf.Max(0, remainingQty)}"
                : $"✓ No unit consumed  ·  Stock: ×{Mathf.Max(0, remainingQty)}";

            return new PotionActivationAlertPayload
            {
                Status = PotionAlertStatus.AlreadyActive,
                ItemId = itemId,
                PotionName = potionName,
                HeroName = heroName,
                Category = cat,
                AccentColor = ResolveCategoryAccentColor(cat, PotionAlertStatus.AlreadyActive),
                Kicker = string.Empty,
                StatusSealText = pt ? "◆ JÁ ATIVA" : "◆ ALREADY ACTIVE",
                Title = pt ? "POÇÃO JÁ ATIVA" : "POTION ALREADY ACTIVE",
                Message = msg,
                CategoryBadge = FormatCategoryLabel(cat, pt),
                TimerOrDurationLine = pt ? $"◆  {FormatDurationCompact(secs)} restantes" : $"◆  {FormatDurationCompact(secs)} remaining",
                EffectSummaryLine = effectLine,
                StockOrProtectionLine = stockLine,
                ActionButtonLabel = string.Empty,
                KeyHintLabel = string.Empty,
                RemainingQuantity = Mathf.Max(0, remainingQty),
                RemainingSeconds = existingBuff != null ? Mathf.Max(0f, existingBuff.RemainingSeconds) : 0f
            };
        }

        public static PotionActivationAlertPayload BuildUnavailablePayload(
            ItemDefinition def,
            CombatUnitState unit,
            string reason,
            int remainingQty,
            bool? portugueseOverride = null)
        {
            bool pt = portugueseOverride ?? LocalizationCatalog.IsPortuguese(GameSettingsManager.CurrentLanguage);
            string itemId = def != null ? def.Id : string.Empty;
            string potionName = def != null ? def.Name : (pt ? "Poção" : "Potion");
            string heroName = unit != null ? unit.DisplayNameWithStars : (pt ? "Herói" : "Hero");
            var cat = PotionBuffSystem.ResolvePotionCategory(itemId);

            string cleanReason = !string.IsNullOrWhiteSpace(reason)
                ? reason.Trim()
                : (pt ? $"Não foi possível utilizar em {heroName} agora." : $"Could not use on {heroName} right now.");

            string stockLine = pt
                ? $"✓ Nenhuma unidade consumida  ·  Estoque: ×{Mathf.Max(0, remainingQty)}"
                : $"✓ No unit consumed  ·  Stock: ×{Mathf.Max(0, remainingQty)}";

            return new PotionActivationAlertPayload
            {
                Status = PotionAlertStatus.Unavailable,
                ItemId = itemId,
                PotionName = potionName,
                HeroName = heroName,
                Category = cat,
                AccentColor = ResolveCategoryAccentColor(cat, PotionAlertStatus.Unavailable),
                Kicker = string.Empty,
                StatusSealText = pt ? "◆ INDISPONÍVEL" : "◆ UNAVAILABLE",
                Title = pt ? "POÇÃO NÃO UTILIZADA" : "POTION NOT USED",
                Message = cleanReason,
                CategoryBadge = FormatCategoryLabel(cat, pt),
                TimerOrDurationLine = pt ? $"Herói: {heroName}" : $"Hero: {heroName}",
                EffectSummaryLine = def != null && !string.IsNullOrWhiteSpace(def.Description) ? def.Description : string.Empty,
                StockOrProtectionLine = stockLine,
                ActionButtonLabel = string.Empty,
                KeyHintLabel = string.Empty,
                RemainingQuantity = Mathf.Max(0, remainingQty),
                RemainingSeconds = 0f
            };
        }

        // =========================================================================
        // API ESTÁTICA DE EXIBIÇÃO
        // =========================================================================

        public static PotionActivationAlertModal ShowActivated(
            ItemDefinition def,
            CombatUnitState unit,
            ActivePotionBuff activeBuff,
            string rawMessage,
            int remainingQty,
            Action onDismissed = null)
        {
            var payload = BuildActivatedPayload(def, unit, activeBuff, rawMessage, remainingQty);
            return ShowInternalStatic(payload, activeBuff, onDismissed);
        }

        public static PotionActivationAlertModal ShowAlreadyActive(
            ItemDefinition def,
            CombatUnitState unit,
            ActivePotionBuff existingBuff,
            int remainingQty,
            Action onDismissed = null)
        {
            var payload = BuildAlreadyActivePayload(def, unit, existingBuff, remainingQty);
            return ShowInternalStatic(payload, existingBuff, onDismissed);
        }

        public static PotionActivationAlertPayload BuildEquipmentActionBlockedPayload(
            ItemDefinition def,
            CombatUnitState unit,
            InventorySystem inventory,
            string reason,
            bool isUnequip = false,
            bool? portugueseOverride = null)
        {
            bool pt = portugueseOverride ?? LocalizationCatalog.IsPortuguese(GameSettingsManager.CurrentLanguage);
            string itemId = def != null ? def.Id : string.Empty;
            string itemName = def != null ? def.Name : LocalizationCatalog.T("Equipamento", "Equipment");
            string heroName = unit != null ? unit.DisplayNameWithStars : LocalizationCatalog.T("Herói", "Hero");

            string cleanReason = !string.IsNullOrWhiteSpace(reason)
                ? reason.Trim()
                : (isUnequip
                    ? LocalizationCatalog.T($"Não foi possível desequipar {itemName}.", $"Could not unequip {itemName}.")
                    : LocalizationCatalog.T($"Não foi possível equipar {itemName} em {heroName}.", $"Could not equip {itemName} on {heroName}."));

            string lower = cleanReason.ToLowerInvariant();
            bool isWeightFull = lower.Contains("peso") || lower.Contains("weight") || lower.Contains("sobrecarg");
            bool isBagSpaceFull = isWeightFull
                || lower.Contains("espaço") || lower.Contains("espaco")
                || lower.Contains("grade") || lower.Contains("bolsa")
                || lower.Contains("mochila") || lower.Contains("cheia")
                || lower.Contains("space") || lower.Contains("full")
                || lower.Contains("bag") || lower.Contains("slot");

            string kicker;
            string seal;
            string title;
            string message;
            string tipLine;
            if (isBagSpaceFull)
            {
                kicker = string.Empty;
                seal = isWeightFull
                    ? LocalizationCatalog.T("◆ EXCESSO DE PESO", "◆ OVERWEIGHT")
                    : LocalizationCatalog.T("◆ MOCHILA SEM ESPAÇO", "◆ BACKPACK FULL");
                title = isWeightFull
                    ? LocalizationCatalog.T("LIMITE DE PESO ATINGIDO", "WEIGHT LIMIT REACHED")
                    : LocalizationCatalog.T("MOCHILA SEM ESPAÇO", "NOT ENOUGH BAG SPACE");
                message = isUnequip
                    ? LocalizationCatalog.T(
                        $"Não há espaço livre na mochila para guardar {itemName}. {cleanReason}",
                        $"There is not enough free space in your bag to store {itemName}. {cleanReason}")
                    : LocalizationCatalog.T(
                        $"Não há espaço livre na mochila para o equipamento substituído. {cleanReason}",
                        $"Not enough free space in your bag for the replaced equipment. {cleanReason}");
                tipLine = LocalizationCatalog.T(
                    "✦ Libere espaço na grade da mochila e tente equipar novamente.",
                    "✦ Free up space in your bag grid and try equipping again.");
            }
            else
            {
                kicker = string.Empty;
                seal = LocalizationCatalog.T("◆ AÇÃO BLOQUEADA", "◆ ACTION BLOCKED");
                title = isUnequip
                    ? LocalizationCatalog.T("NÃO FOI POSSÍVEL DESEQUIPAR", "COULD NOT UNEQUIP")
                    : LocalizationCatalog.T("NÃO FOI POSSÍVEL EQUIPAR", "COULD NOT EQUIP");
                message = cleanReason;
                tipLine = LocalizationCatalog.T(
                    "✦ Nenhum item foi alterado ou perdido.",
                    "✦ No item was modified or lost.");
            }

            string bagTelemetry = string.Empty;
            if (inventory != null)
            {
                float curW = inventory.CurrentWeight;
                float maxW = inventory.MaxWeight;
                int usedCells = inventory.UsedGridCells;
                int totalCells = Math.Max(1, InventorySystem.GridColumns * inventory.EffectiveGridRows);
                bagTelemetry = inventory.InfiniteBackpack || maxW > 100000f
                    ? LocalizationCatalog.T($"Grade: {usedCells}/{totalCells} células", $"Grid: {usedCells}/{totalCells} cells")
                    : LocalizationCatalog.T($"Grade: {usedCells}/{totalCells}  ·  Peso: {curW:0.0}/{maxW:0.0} kg", $"Grid: {usedCells}/{totalCells}  ·  Weight: {curW:0.0}/{maxW:0.0} kg");
            }

            return new PotionActivationAlertPayload
            {
                Status = PotionAlertStatus.Unavailable,
                ItemId = itemId,
                PotionName = itemName,
                HeroName = heroName,
                Category = PotionBuffCategory.None,
                AccentColor = isBagSpaceFull
                    ? new Color(1.00f, 0.56f, 0.24f, 1f)
                    : new Color(0.96f, 0.36f, 0.42f, 1f),
                Kicker = kicker,
                StatusSealText = seal,
                Title = title,
                Message = message,
                CategoryBadge = LocalizationCatalog.T("EQUIPAMENTO", "EQUIPMENT"),
                TimerOrDurationLine = !string.IsNullOrEmpty(bagTelemetry) ? bagTelemetry : (pt ? $"Herói: {heroName}" : $"Hero: {heroName}"),
                EffectSummaryLine = tipLine,
                StockOrProtectionLine = LocalizationCatalog.T(
                    $"✓ Equipamento preservado  ·  Herói: {heroName}",
                    $"✓ Gear preserved  ·  Hero: {heroName}"),
                ActionButtonLabel = string.Empty,
                KeyHintLabel = string.Empty,
                RemainingQuantity = inventory != null && !string.IsNullOrEmpty(itemId) ? inventory.GetCount(itemId) : 0,
                RemainingSeconds = 0f
            };
        }

        public static PotionActivationAlertPayload BuildFoodOrDrinkActivatedPayload(
            ItemDefinition def,
            CombatUnitState unit,
            ActiveFoodBuff activeFoodBuff,
            string rawMessage,
            int remainingQty,
            bool? portugueseOverride = null)
        {
            bool pt = portugueseOverride ?? LocalizationCatalog.IsPortuguese(GameSettingsManager.CurrentLanguage);
            bool isDrink = def != null && def.IsDrink;
            string itemId = def != null ? def.Id : (activeFoodBuff != null ? activeFoodBuff.FoodId : string.Empty);
            string itemName = def != null ? def.Name : (activeFoodBuff != null ? activeFoodBuff.Name : (isDrink ? (pt ? "Bebida" : "Beverage") : (pt ? "Alimento" : "Food")));
            string heroName = unit != null ? unit.DisplayNameWithStars : (pt ? "Herói" : "Hero");

            string durationText;
            if (activeFoodBuff != null && activeFoodBuff.RemainingSeconds > 0f)
            {
                string timeStr = FormatDurationCompact(Mathf.Max(activeFoodBuff.TotalSeconds, activeFoodBuff.RemainingSeconds));
                durationText = pt ? $"◆  Duração: {timeStr}" : $"◆  Duration: {timeStr}";
            }
            else
            {
                durationText = isDrink
                    ? (pt ? "✦  Hidratação Instantânea" : "✦  Instant Hydration")
                    : (pt ? "✦  Nutrição Instantânea" : "✦  Instant Nutrition");
            }

            string buffSummary = activeFoodBuff != null ? activeFoodBuff.BuildCompactSummary(english: !pt) : string.Empty;
            string effectLine;
            if (!string.IsNullOrWhiteSpace(buffSummary))
                effectLine = $"✦  {buffSummary}";
            else if (def != null && !string.IsNullOrWhiteSpace(def.Description))
                effectLine = $"✦  {def.Description}";
            else
                effectLine = string.Empty;

            string msg = !string.IsNullOrWhiteSpace(rawMessage)
                ? rawMessage.Trim()
                : (pt ? $"Aplicado em {heroName}" : $"Applied to {heroName}");

            string stockLine = remainingQty > 0
                ? (pt ? $"Restam ×{remainingQty} na mochila  ·  Herói: {heroName}" : $"×{remainingQty} remaining in bag  ·  Hero: {heroName}")
                : (pt ? $"Última unidade utilizada  ·  Herói: {heroName}" : $"Last unit consumed  ·  Hero: {heroName}");

            Color accent = isDrink
                ? new Color(0.24f, 0.90f, 1.00f, 1f)
                : new Color(0.36f, 0.96f, 0.66f, 1f);

            return new PotionActivationAlertPayload
            {
                Status = PotionAlertStatus.Activated,
                ItemId = itemId,
                PotionName = itemName,
                HeroName = heroName,
                Category = PotionBuffCategory.None,
                AccentColor = accent,
                Kicker = string.Empty,
                StatusSealText = isDrink
                    ? (pt ? "✦ HIDRATADO" : "✦ HYDRATED")
                    : (pt ? "✦ NUTRIDO" : "✦ NOURISHED"),
                Title = isDrink
                    ? (pt ? "BEBIDA CONSUMIDA" : "BEVERAGE CONSUMED")
                    : (pt ? "ALIMENTO CONSUMIDO" : "FOOD CONSUMED"),
                Message = msg,
                CategoryBadge = isDrink
                    ? (pt ? "BEBIDA" : "BEVERAGE")
                    : (pt ? "ALIMENTO" : "FOOD"),
                TimerOrDurationLine = durationText,
                EffectSummaryLine = effectLine,
                StockOrProtectionLine = stockLine,
                ActionButtonLabel = string.Empty,
                KeyHintLabel = string.Empty,
                RemainingQuantity = Mathf.Max(0, remainingQty),
                RemainingSeconds = activeFoodBuff != null ? Mathf.Max(0f, activeFoodBuff.RemainingSeconds) : 0f
            };
        }

        public static PotionActivationAlertPayload BuildFoodOrDrinkAlreadyActivePayload(
            ItemDefinition def,
            CombatUnitState unit,
            ActiveFoodBuff existingFoodBuff,
            string reason,
            int remainingQty,
            bool? portugueseOverride = null)
        {
            bool pt = portugueseOverride ?? LocalizationCatalog.IsPortuguese(GameSettingsManager.CurrentLanguage);
            bool isDrink = (def != null && def.IsDrink) || (existingFoodBuff != null && existingFoodBuff.IsDrink);
            string itemId = def != null ? def.Id : (existingFoodBuff != null ? existingFoodBuff.FoodId : string.Empty);
            string itemName = def != null ? def.Name : (existingFoodBuff != null ? existingFoodBuff.Name : (isDrink ? (pt ? "Bebida" : "Beverage") : (pt ? "Alimento" : "Food")));
            string activeName = existingFoodBuff != null && !string.IsNullOrWhiteSpace(existingFoodBuff.Name) ? existingFoodBuff.Name : itemName;
            string heroName = unit != null ? unit.DisplayNameWithStars : (pt ? "Herói" : "Hero");
            int secs = existingFoodBuff != null ? Math.Max(1, (int)Math.Ceiling(existingFoodBuff.RemainingSeconds)) : 1;

            string msg = !string.IsNullOrWhiteSpace(reason)
                ? reason.Trim()
                : (pt ? $"{heroName} já está sob o efeito de {activeName}." : $"{heroName} is already under the effect of {activeName}.");

            string summary = existingFoodBuff != null ? existingFoodBuff.BuildCompactSummary(english: !pt) : string.Empty;
            string effectLine = !string.IsNullOrWhiteSpace(summary)
                ? (pt ? $"Efeito em vigor: {summary}" : $"Active effect: {summary}")
                : (pt ? $"Efeito em vigor: {activeName}" : $"Active effect: {activeName}");

            string stockLine = pt
                ? $"✓ Nenhuma unidade consumida  ·  Estoque: ×{Mathf.Max(0, remainingQty)}"
                : $"✓ No unit consumed  ·  Stock: ×{Mathf.Max(0, remainingQty)}";

            return new PotionActivationAlertPayload
            {
                Status = PotionAlertStatus.AlreadyActive,
                ItemId = itemId,
                PotionName = itemName,
                HeroName = heroName,
                Category = PotionBuffCategory.None,
                AccentColor = new Color(1.00f, 0.66f, 0.24f, 1f),
                Kicker = string.Empty,
                StatusSealText = isDrink
                    ? (pt ? "◆ JÁ ATIVA" : "◆ ALREADY ACTIVE")
                    : (pt ? "◆ JÁ ATIVO" : "◆ ALREADY ACTIVE"),
                Title = isDrink
                    ? (pt ? "BEBIDA JÁ ATIVA" : "BEVERAGE ALREADY ACTIVE")
                    : (pt ? "ALIMENTO JÁ ATIVO" : "FOOD ALREADY ACTIVE"),
                Message = msg,
                CategoryBadge = isDrink
                    ? (pt ? "BEBIDA" : "BEVERAGE")
                    : (pt ? "ALIMENTO" : "FOOD"),
                TimerOrDurationLine = pt ? $"◆  {FormatDurationCompact(secs)} restantes" : $"◆  {FormatDurationCompact(secs)} remaining",
                EffectSummaryLine = effectLine,
                StockOrProtectionLine = stockLine,
                ActionButtonLabel = string.Empty,
                KeyHintLabel = string.Empty,
                RemainingQuantity = Mathf.Max(0, remainingQty),
                RemainingSeconds = existingFoodBuff != null ? Mathf.Max(0f, existingFoodBuff.RemainingSeconds) : 0f
            };
        }

        public static PotionActivationAlertPayload BuildFoodOrDrinkUnavailablePayload(
            ItemDefinition def,
            CombatUnitState unit,
            string reason,
            int remainingQty,
            bool? portugueseOverride = null)
        {
            bool pt = portugueseOverride ?? LocalizationCatalog.IsPortuguese(GameSettingsManager.CurrentLanguage);
            bool isDrink = def != null && def.IsDrink;
            string itemId = def != null ? def.Id : string.Empty;
            string itemName = def != null ? def.Name : (isDrink ? (pt ? "Bebida" : "Beverage") : (pt ? "Alimento" : "Food"));
            string heroName = unit != null ? unit.DisplayNameWithStars : (pt ? "Herói" : "Hero");

            string cleanReason = !string.IsNullOrWhiteSpace(reason)
                ? reason.Trim()
                : (pt ? $"Não foi possível consumir em {heroName} agora." : $"Could not consume on {heroName} right now.");

            string stockLine = pt
                ? $"✓ Nenhuma unidade consumida  ·  Estoque: ×{Mathf.Max(0, remainingQty)}"
                : $"✓ No unit consumed  ·  Stock: ×{Mathf.Max(0, remainingQty)}";

            return new PotionActivationAlertPayload
            {
                Status = PotionAlertStatus.Unavailable,
                ItemId = itemId,
                PotionName = itemName,
                HeroName = heroName,
                Category = PotionBuffCategory.None,
                AccentColor = new Color(1.00f, 0.56f, 0.24f, 1f),
                Kicker = string.Empty,
                StatusSealText = pt ? "◆ INDISPONÍVEL" : "◆ UNAVAILABLE",
                Title = isDrink
                    ? (pt ? "BEBIDA NÃO UTILIZADA" : "BEVERAGE NOT USED")
                    : (pt ? "ALIMENTO NÃO UTILIZADO" : "FOOD NOT USED"),
                Message = cleanReason,
                CategoryBadge = isDrink
                    ? (pt ? "BEBIDA" : "BEVERAGE")
                    : (pt ? "ALIMENTO" : "FOOD"),
                TimerOrDurationLine = pt ? $"Herói: {heroName}" : $"Hero: {heroName}",
                EffectSummaryLine = def != null && !string.IsNullOrWhiteSpace(def.Description) ? def.Description : string.Empty,
                StockOrProtectionLine = stockLine,
                ActionButtonLabel = string.Empty,
                KeyHintLabel = string.Empty,
                RemainingQuantity = Mathf.Max(0, remainingQty),
                RemainingSeconds = 0f
            };
        }

        public static PotionActivationAlertModal ShowFoodOrDrinkActivated(
            ItemDefinition def,
            CombatUnitState unit,
            ActiveFoodBuff activeFoodBuff,
            string rawMessage,
            int remainingQty,
            Action onDismissed = null)
        {
            var payload = BuildFoodOrDrinkActivatedPayload(def, unit, activeFoodBuff, rawMessage, remainingQty);
            return ShowInternalStatic(payload, null, onDismissed, activeFoodBuff);
        }

        public static PotionActivationAlertModal ShowFoodOrDrinkAlreadyActive(
            ItemDefinition def,
            CombatUnitState unit,
            ActiveFoodBuff existingFoodBuff,
            string reason,
            int remainingQty,
            Action onDismissed = null)
        {
            var payload = BuildFoodOrDrinkAlreadyActivePayload(def, unit, existingFoodBuff, reason, remainingQty);
            return ShowInternalStatic(payload, null, onDismissed, existingFoodBuff);
        }

        public static PotionActivationAlertModal ShowFoodOrDrinkUnavailable(
            ItemDefinition def,
            CombatUnitState unit,
            string reason,
            int remainingQty,
            Action onDismissed = null)
        {
            var payload = BuildFoodOrDrinkUnavailablePayload(def, unit, reason, remainingQty);
            return ShowInternalStatic(payload, null, onDismissed, null);
        }

        public static PotionActivationAlertModal ShowUnavailable(
            ItemDefinition def,
            CombatUnitState unit,
            string reason,
            int remainingQty,
            Action onDismissed = null)
        {
            var payload = BuildUnavailablePayload(def, unit, reason, remainingQty);
            return ShowInternalStatic(payload, null, onDismissed);
        }

        public static PotionActivationAlertModal ShowEquipmentActionBlocked(
            ItemDefinition def,
            CombatUnitState unit,
            InventorySystem inventory,
            string reason,
            bool isUnequip = false,
            Action onDismissed = null)
        {
            var payload = BuildEquipmentActionBlockedPayload(def, unit, inventory, reason, isUnequip);
            return ShowInternalStatic(payload, null, onDismissed);
        }

        public static PotionActivationAlertModal Show(PotionActivationAlertPayload payload, Action onDismissed = null)
        {
            return ShowInternalStatic(payload, null, onDismissed);
        }

        private static PotionActivationAlertModal ShowInternalStatic(
            PotionActivationAlertPayload payload,
            ActivePotionBuff liveBuff,
            Action onDismissed,
            ActiveFoodBuff liveFoodBuff = null)
        {
            if (payload == null) return null;
            var inst = EnsureInstance();
            if (inst == null) return null;
            inst.ShowInternal(payload, liveBuff, onDismissed, liveFoodBuff);
            return inst;
        }

        public static void DismissIfOpen()
        {
            if (_instance != null && _instance.IsOpen)
                _instance.Dismiss();
        }

        /// <summary>Limpa o host singleton em testes EditMode para isolamento total entre cenários.</summary>
        public static void ResetForTests()
        {
            if (_instance != null)
            {
                var go = _instance.gameObject;
                _instance.FinishHideImmediate();
                _instance = null;
                if (go != null)
                {
                    if (Application.isPlaying) Destroy(go);
                    else DestroyImmediate(go);
                }
            }
            LastDismissedFrame = -999;
        }

        private static PotionActivationAlertModal EnsureInstance()
        {
            if (_instance != null) return _instance;
            var existing = FindFirstObjectByType<PotionActivationAlertModal>();
            if (existing != null)
            {
                _instance = existing;
                return _instance;
            }
            var host = new GameObject("PotionActivationAlertModal_Host");
            if (Application.isPlaying)
                DontDestroyOnLoad(host);
            _instance = host.AddComponent<PotionActivationAlertModal>();
            return _instance;
        }

        // =========================================================================
        // CICLO DE EXIBIÇÃO E FECHAMENTO
        // =========================================================================

        private void ShowInternal(PotionActivationAlertPayload payload, ActivePotionBuff liveBuff, Action onDismissed, ActiveFoodBuff liveFoodBuff = null)
        {
            _activePayload = payload;
            _trackedLiveBuff = liveBuff;
            _trackedLiveFoodBuff = liveFoodBuff;
            _onDismissed = onDismissed;

            EnsureUi();
            if (_scrim == null || _window == null) return;

            _openedFrame = Time.frameCount;
            _isClosing = false;
            _closeTimer = 0f;
            _autoDismissDuration = AutoDismissDurationSeconds;
            _autoDismissTimer = _autoDismissDuration;
            _isOpen = true;
            _vfxTime = 0f;

            ApplyPayloadToView(payload);
            if (_timerBarFill != null)
                _timerBarFill.style.width = Length.Percent(100f);

            _scrim.pickingMode = PickingMode.Position;
            _scrim.RemoveFromClassList("pd-pa-scrim--closing");
            _scrim.style.display = DisplayStyle.Flex;
            _scrim.BringToFront();
            UIInputBlocker.RegisterPickArea(_scrim);

            _window.RemoveFromClassList("pd-pa-window--closing");
            if (Application.isPlaying && !PerformanceProfile.IsLowSpec)
            {
                _scrim.AddToClassList("pd-pa-scrim--entering");
                _window.AddToClassList("pd-pa-window--entering");
                _window.schedule.Execute(() =>
                {
                    _scrim?.RemoveFromClassList("pd-pa-scrim--entering");
                    _window?.RemoveFromClassList("pd-pa-window--entering");
                }).ExecuteLater(16);
            }
            else
            {
                _scrim.RemoveFromClassList("pd-pa-scrim--entering");
                _window.RemoveFromClassList("pd-pa-window--entering");
            }

            GameCursorTheme.SetUiPointerRequired("potion-activation-alert", true);
            SfxBus.RaisePanel("potion-activation-alert", true);
            UpdateAmbientVisuals(0f);
            StartVfxLoop();
        }

        public void Dismiss()
        {
            if (!_isOpen) return;
            _isOpen = false;
            _autoDismissTimer = 0f;
            _trackedLiveBuff = null;
            _trackedLiveFoodBuff = null;
            LastDismissedFrame = Time.frameCount;
            GameCursorTheme.SetUiPointerRequired("potion-activation-alert", false);
            SfxBus.RaisePanel("potion-activation-alert", false);

            if (_scrim != null)
            {
                _scrim.pickingMode = PickingMode.Ignore;
                UIInputBlocker.UnregisterPickArea(_scrim);
            }

            if (_scrim != null && Application.isPlaying && !PerformanceProfile.IsLowSpec)
            {
                _isClosing = true;
                _closeTimer = CloseAnimationDuration;
                _scrim.AddToClassList("pd-pa-scrim--closing");
                _window?.AddToClassList("pd-pa-window--closing");
            }
            else
            {
                FinishHideImmediate();
            }

            var cb = _onDismissed;
            _onDismissed = null;
            cb?.Invoke();
        }

        private void FinishHideImmediate()
        {
            _isClosing = false;
            _closeTimer = 0f;
            _autoDismissTimer = 0f;
            _trackedLiveBuff = null;
            _trackedLiveFoodBuff = null;
            StopVfxLoop();
            if (_scrim != null)
            {
                _scrim.pickingMode = PickingMode.Ignore;
                _scrim.style.display = DisplayStyle.None;
                _scrim.RemoveFromClassList("pd-pa-scrim--closing");
                _scrim.RemoveFromClassList("pd-pa-scrim--entering");
                _window?.RemoveFromClassList("pd-pa-window--closing");
                _window?.RemoveFromClassList("pd-pa-window--entering");
                UIInputBlocker.UnregisterPickArea(_scrim);
            }
        }

        private void ApplyPayloadToView(PotionActivationAlertPayload p)
        {
            _window.RemoveFromClassList("pd-pa-window--activated");
            _window.RemoveFromClassList("pd-pa-window--already-active");
            _window.RemoveFromClassList("pd-pa-window--unavailable");

            switch (p.Status)
            {
                case PotionAlertStatus.Activated:
                    _window.AddToClassList("pd-pa-window--activated");
                    break;
                case PotionAlertStatus.AlreadyActive:
                    _window.AddToClassList("pd-pa-window--already-active");
                    break;
                default:
                    _window.AddToClassList("pd-pa-window--unavailable");
                    break;
            }

            bool isActivated = p.Status == PotionAlertStatus.Activated;
            Texture2D frameTex = isActivated ? _successFrameTex : _errorFrameTex;
            if (_frameArt != null)
            {
                _frameArt.style.backgroundImage = frameTex != null ? new StyleBackground(frameTex) : StyleKeyword.None;
                _frameArt.style.display = frameTex != null ? DisplayStyle.Flex : DisplayStyle.None;
            }

            Texture2D iconTex = SplitCharacterModalPanel.ResolveItemIconTexture(p.ItemId);
            if (iconTex == null)
                iconTex = isActivated ? _successCrestTex : _errorCrestTex;
            if (_potionIcon != null)
                _potionIcon.style.backgroundImage = iconTex != null ? new StyleBackground(iconTex) : StyleKeyword.None;

            if (_medallionRing != null)
            {
                Color ringCol = p.AccentColor;
                _medallionRing.style.borderTopColor = ringCol;
                _medallionRing.style.borderBottomColor = ringCol;
                _medallionRing.style.borderLeftColor = ringCol;
                _medallionRing.style.borderRightColor = ringCol;
            }

            if (_timerBarFill != null)
                _timerBarFill.style.backgroundColor = p.AccentColor;

            ApplyBackdropAuraAndParticlePalette(p);

            if (_statusSealLabel != null)
            {
                _statusSealLabel.text = p.StatusSealText ?? string.Empty;
                _statusSealLabel.style.display = string.IsNullOrWhiteSpace(p.StatusSealText) ? DisplayStyle.None : DisplayStyle.Flex;
            }
            if (_titleLabel != null) _titleLabel.text = p.Title ?? string.Empty;
            if (_potionNameLabel != null)
            {
                _potionNameLabel.text = p.PotionName ?? string.Empty;
                _potionNameLabel.style.display = string.IsNullOrWhiteSpace(p.PotionName) ? DisplayStyle.None : DisplayStyle.Flex;
            }
            if (_messageLabel != null)
            {
                _messageLabel.text = p.Message ?? string.Empty;
                _messageLabel.style.display = string.IsNullOrWhiteSpace(p.Message) ? DisplayStyle.None : DisplayStyle.Flex;
            }

            if (_catPillLabel != null)
            {
                _catPillLabel.text = p.CategoryBadge ?? string.Empty;
                _catPillLabel.style.display = string.IsNullOrWhiteSpace(p.CategoryBadge) ? DisplayStyle.None : DisplayStyle.Flex;
            }
            if (_timerPillLabel != null)
            {
                _timerPillLabel.text = p.TimerOrDurationLine ?? string.Empty;
                _timerPillLabel.style.display = string.IsNullOrWhiteSpace(p.TimerOrDurationLine) ? DisplayStyle.None : DisplayStyle.Flex;
            }
            if (_effectLineLabel != null)
            {
                _effectLineLabel.text = p.EffectSummaryLine ?? string.Empty;
                _effectLineLabel.style.display = string.IsNullOrWhiteSpace(p.EffectSummaryLine) ? DisplayStyle.None : DisplayStyle.Flex;
            }
            if (_stockLineLabel != null)
            {
                _stockLineLabel.text = p.StockOrProtectionLine ?? string.Empty;
                _stockLineLabel.style.display = string.IsNullOrWhiteSpace(p.StockOrProtectionLine) ? DisplayStyle.None : DisplayStyle.Flex;
            }
            if (_telemetryBox != null)
            {
                bool hasAny = !string.IsNullOrWhiteSpace(p.CategoryBadge)
                              || !string.IsNullOrWhiteSpace(p.TimerOrDurationLine)
                              || !string.IsNullOrWhiteSpace(p.EffectSummaryLine)
                              || !string.IsNullOrWhiteSpace(p.StockOrProtectionLine);
                _telemetryBox.style.display = hasAny ? DisplayStyle.Flex : DisplayStyle.None;
            }
        }

        private void Update()
        {
            if (_isClosing)
            {
                _closeTimer -= Time.unscaledDeltaTime;
                if (_closeTimer <= 0f)
                    FinishHideImmediate();
                return;
            }

            if (!_isOpen) return;
            if (Time.frameCount <= _openedFrame) return;

            var kb = Keyboard.current;
            bool escPressed = (kb != null && kb.escapeKey.wasPressedThisFrame)
                              || DesktopInputRouter.WasCloseModalPressed();
            if (escPressed)
            {
                Dismiss();
                return;
            }

            _autoDismissTimer -= Time.unscaledDeltaTime;
            if (_timerBarFill != null && _autoDismissDuration > 0.01f)
            {
                float pct = Mathf.Clamp01(_autoDismissTimer / _autoDismissDuration) * 100f;
                _timerBarFill.style.width = Length.Percent(pct);
            }
            if (_autoDismissTimer <= 0f)
            {
                Dismiss();
            }
        }

        private void OnDestroy()
        {
            if (_instance == this) _instance = null;
            StopVfxLoop();
            GameCursorTheme.SetUiPointerRequired("potion-activation-alert", false);
            if (_scrim != null)
            {
                UIInputBlocker.UnregisterPickArea(_scrim);
                _scrim.RemoveFromHierarchy();
                _scrim = null;
            }
            if (_document != null && _document.rootVisualElement != null)
                UIInputBlocker.UnregisterPanelRoot(_document.rootVisualElement);
            if (_docGo != null)
            {
                if (Application.isPlaying) Destroy(_docGo);
                else DestroyImmediate(_docGo);
                _docGo = null;
                _document = null;
            }
            if (_panelSettings != null)
            {
                if (Application.isPlaying) Destroy(_panelSettings);
                else DestroyImmediate(_panelSettings);
                _panelSettings = null;
            }
            _built = false;
            _isOpen = false;
            _isClosing = false;
        }

        // =========================================================================
        // CONSTRUÇÃO DA INTERFACE UI TOOLKIT
        // =========================================================================

        private void EnsureUi()
        {
            if (_built && _scrim != null && _docGo != null) return;

            UguiEventSystemBootstrap.Ensure();
            LoadVisualAssets();

            _docGo = new GameObject("PotionActivationAlertModal_UIDoc");
            if (Application.isPlaying)
                DontDestroyOnLoad(_docGo);
            else if (gameObject.scene.IsValid())
                SceneManager.MoveGameObjectToScene(_docGo, gameObject.scene);

            _docGo.SetActive(false);
            _document = _docGo.AddComponent<UIDocument>();

            var sharedPs = Resources.Load<PanelSettings>("UI/RuntimePanelSettings");
            _panelSettings = sharedPs != null
                ? Instantiate(sharedPs)
                : ScriptableObject.CreateInstance<PanelSettings>();
            if (_panelSettings.themeStyleSheet == null)
            {
                var defaultTheme = Resources.Load<ThemeStyleSheet>("UI/UnityDefaultRuntimeTheme");
                if (defaultTheme != null) _panelSettings.themeStyleSheet = defaultTheme;
            }
            _panelSettings.scaleMode = PanelScaleMode.ScaleWithScreenSize;
            _panelSettings.referenceResolution = new Vector2Int(1920, 1080);
            _panelSettings.screenMatchMode = PanelScreenMatchMode.MatchWidthOrHeight;
            _panelSettings.match = 0.5f;
            _panelSettings.sortingOrder = ModalSortingOrder;
            _document.panelSettings = _panelSettings;
            _docGo.SetActive(true);

            var root = _document.rootVisualElement;
            root.Clear();
            root.pickingMode = PickingMode.Ignore;
            root.AddToClassList("pd-pa-root");
            if (_sheet != null) root.styleSheets.Add(_sheet);
            UIInputBlocker.RegisterPanelRoot(root);

            _scrim = new VisualElement { name = "PotionAlertScrim", pickingMode = PickingMode.Position };
            _scrim.AddToClassList("pd-pa-scrim");
            _scrim.style.display = DisplayStyle.None;
            _scrim.RegisterCallback<ClickEvent>(evt =>
            {
                if (Time.frameCount > _openedFrame)
                    Dismiss();
            });
            root.Add(_scrim);

            _vfxLayer = new VisualElement { name = "PotionAlertVfx", pickingMode = PickingMode.Ignore };
            _vfxLayer.AddToClassList("pd-pa-vfx-layer");
            BuildCosmicParticleBackdrop(_vfxLayer);
            _scrim.Add(_vfxLayer);

            _window = new VisualElement { name = "PotionAlertWindow", pickingMode = PickingMode.Position };
            _window.AddToClassList("pd-pa-window");
            _scrim.Add(_window);

            var bg = new VisualElement { pickingMode = PickingMode.Ignore };
            bg.AddToClassList("pd-pa-bg");
            _window.Add(bg);

            var content = new VisualElement { pickingMode = PickingMode.Ignore };
            content.AddToClassList("pd-pa-content");

            var medallionWrap = new VisualElement { name = "PotionAlertMedallion", pickingMode = PickingMode.Ignore };
            medallionWrap.AddToClassList("pd-pa-medallion-wrap");
            _medallionAura = new VisualElement { pickingMode = PickingMode.Ignore };
            _medallionAura.AddToClassList("pd-pa-medallion-aura");
            if (_particleOrbTex != null)
                _medallionAura.style.backgroundImage = new StyleBackground(_particleOrbTex);
            medallionWrap.Add(_medallionAura);

            _medallionRing = new VisualElement { pickingMode = PickingMode.Ignore };
            _medallionRing.AddToClassList("pd-pa-medallion-ring");
            medallionWrap.Add(_medallionRing);

            var medallionClip = new VisualElement { name = "PotionAlertIconClip", pickingMode = PickingMode.Ignore };
            medallionClip.AddToClassList("pd-pa-medallion-clip");
            _potionIcon = new VisualElement { name = "PotionAlertIcon", pickingMode = PickingMode.Ignore };
            _potionIcon.AddToClassList("pd-pa-potion-icon");
            medallionClip.Add(_potionIcon);
            medallionWrap.Add(medallionClip);

            _statusSealLabel = new Label("") { name = "PotionAlertSeal", pickingMode = PickingMode.Ignore };
            _statusSealLabel.AddToClassList("pd-pa-status-seal");
            ApplyBodyFont(_statusSealLabel);
            medallionWrap.Add(_statusSealLabel);
            content.Add(medallionWrap);

            _titleLabel = new Label("") { name = "PotionAlertTitle", pickingMode = PickingMode.Ignore };
            _titleLabel.AddToClassList("pd-pa-title");
            ApplyTitleFont(_titleLabel);
            content.Add(_titleLabel);

            _potionNameLabel = new Label("") { name = "PotionAlertItemName", pickingMode = PickingMode.Ignore };
            _potionNameLabel.AddToClassList("pd-pa-potion-name");
            ApplyBodyFont(_potionNameLabel);
            content.Add(_potionNameLabel);

            var div = new VisualElement { pickingMode = PickingMode.Ignore };
            div.AddToClassList("pd-pa-divider");
            var wingL = new VisualElement { pickingMode = PickingMode.Ignore }; wingL.AddToClassList("pd-pa-divider-wing");
            var beamL = new VisualElement { pickingMode = PickingMode.Ignore }; beamL.AddToClassList("pd-pa-divider-beam");
            var gem = new VisualElement { pickingMode = PickingMode.Ignore }; gem.AddToClassList("pd-pa-divider-gem");
            var beamR = new VisualElement { pickingMode = PickingMode.Ignore }; beamR.AddToClassList("pd-pa-divider-beam");
            var wingR = new VisualElement { pickingMode = PickingMode.Ignore }; wingR.AddToClassList("pd-pa-divider-wing");
            div.Add(wingL); div.Add(beamL); div.Add(gem); div.Add(beamR); div.Add(wingR);
            content.Add(div);

            _messageLabel = new Label("") { name = "PotionAlertMessage", pickingMode = PickingMode.Ignore };
            _messageLabel.AddToClassList("pd-pa-message");
            ApplyBodyFont(_messageLabel);
            content.Add(_messageLabel);

            _telemetryBox = new VisualElement { name = "PotionAlertTelemetry", pickingMode = PickingMode.Ignore };
            _telemetryBox.AddToClassList("pd-pa-telemetry");
            var topRow = new VisualElement { pickingMode = PickingMode.Ignore };
            topRow.AddToClassList("pd-pa-telemetry-top");
            _catPillLabel = new Label("") { name = "PotionAlertCategoryPill", pickingMode = PickingMode.Ignore };
            _catPillLabel.AddToClassList("pd-pa-cat-pill");
            ApplyBodyFont(_catPillLabel);
            topRow.Add(_catPillLabel);

            _timerPillLabel = new Label("") { name = "PotionAlertTimerPill", pickingMode = PickingMode.Ignore };
            _timerPillLabel.AddToClassList("pd-pa-timer-pill");
            ApplyBodyFont(_timerPillLabel);
            topRow.Add(_timerPillLabel);
            _telemetryBox.Add(topRow);

            _effectLineLabel = new Label("") { name = "PotionAlertEffectLine", pickingMode = PickingMode.Ignore };
            _effectLineLabel.AddToClassList("pd-pa-effect-line");
            ApplyBodyFont(_effectLineLabel);
            _telemetryBox.Add(_effectLineLabel);

            _stockLineLabel = new Label("") { name = "PotionAlertStockLine", pickingMode = PickingMode.Ignore };
            _stockLineLabel.AddToClassList("pd-pa-stock-line");
            ApplyBodyFont(_stockLineLabel);
            _telemetryBox.Add(_stockLineLabel);

            var timerBarTrack = new VisualElement { name = "PotionAlertTimerTrack", pickingMode = PickingMode.Ignore };
            timerBarTrack.AddToClassList("pd-pa-timer-bar-track");
            _timerBarFill = new VisualElement { name = "PotionAlertTimerFill", pickingMode = PickingMode.Ignore };
            _timerBarFill.AddToClassList("pd-pa-timer-bar-fill");
            timerBarTrack.Add(_timerBarFill);
            _telemetryBox.Add(timerBarTrack);

            content.Add(_telemetryBox);

            _window.Add(content);

            _frameArt = new VisualElement { name = "PotionAlertFrameArt", pickingMode = PickingMode.Ignore };
            _frameArt.AddToClassList("pd-pa-frame-art");
            _window.Add(_frameArt);

            _built = true;
        }

        private void LoadVisualAssets()
        {
            if (_sheet == null) _sheet = Resources.Load<StyleSheet>(StyleSheetResource);
            if (_successFrameTex == null) _successFrameTex = Resources.Load<Texture2D>(SaveLoadAlertModal.SuccessFrameArtResource);
            if (_errorFrameTex == null) _errorFrameTex = Resources.Load<Texture2D>(SaveLoadAlertModal.ErrorFrameArtResource);
            if (_successCrestTex == null) _successCrestTex = Resources.Load<Texture2D>(SaveLoadAlertModal.SuccessCrestArtResource);
            if (_errorCrestTex == null) _errorCrestTex = Resources.Load<Texture2D>(SaveLoadAlertModal.ErrorCrestArtResource);
            if (_successAuraTex == null) _successAuraTex = Resources.Load<Texture2D>(SaveLoadAlertModal.SuccessAuraArtResource);
            if (_errorAuraTex == null) _errorAuraTex = Resources.Load<Texture2D>(SaveLoadAlertModal.ErrorAuraArtResource);
            if (_particleOrbTex == null) _particleOrbTex = Resources.Load<Texture2D>(SaveLoadAlertModal.ParticleOrbArtResource);
            if (_particleStarTex == null) _particleStarTex = Resources.Load<Texture2D>(SaveLoadAlertModal.ParticleStarArtResource);
            if (_particleStreakTex == null) _particleStreakTex = Resources.Load<Texture2D>(SaveLoadAlertModal.ParticleStreakArtResource);
        }

        private static void ApplyTitleFont(VisualElement el)
        {
            if (el == null) return;
            var f = CosmicNameStyle.DisplayFont;
            if (f != null)
                el.style.unityFontDefinition = new StyleFontDefinition(FontDefinition.FromFont(f));
        }

        private static void ApplyBodyFont(VisualElement el)
        {
            if (el == null) return;
            var f = PartyUiKit.BodyFont;
            if (f != null)
                el.style.unityFontDefinition = new StyleFontDefinition(FontDefinition.FromFont(f));
        }

        // =========================================================================
        // VFX CÓSMICO EM GPU (NEBULOSA + 64 PARTÍCULAS + CONTAGEM AO VIVO)
        // =========================================================================

        private void BuildCosmicParticleBackdrop(VisualElement host)
        {
            _particles.Clear();

            _nebulaPrimary = new VisualElement { name = "PotionNebulaPrimary", pickingMode = PickingMode.Ignore };
            _nebulaPrimary.AddToClassList("pd-pa-nebula-primary");
            host.Add(_nebulaPrimary);

            _nebulaSecondary = new VisualElement { name = "PotionNebulaSecondary", pickingMode = PickingMode.Ignore };
            _nebulaSecondary.AddToClassList("pd-pa-nebula-secondary");
            host.Add(_nebulaSecondary);

            _particleField = new VisualElement { name = "PotionParticleField", pickingMode = PickingMode.Ignore };
            _particleField.AddToClassList("pd-pa-particle-field");
            host.Add(_particleField);

            for (int i = 0; i < BurstStreakCount; i++)
            {
                float h1 = Hash01(i * 19 + 5);
                float h2 = Hash01(i * 31 + 13);
                float angle = (i / (float)BurstStreakCount) * Mathf.PI * 2f + (h1 - 0.5f) * 0.22f;
                float w = Mathf.Lerp(40f, 88f, h2);
                float h = Mathf.Lerp(10f, 17f, h1);
                var el = CreateParticleElement(_particleStreakTex, w, h);
                _particleField.Add(el);
                _particles.Add(new ParticleNode
                {
                    Kind = ParticleKind.BurstStreak,
                    El = el,
                    BaseAngle = angle,
                    StartRx = Mathf.Lerp(230f, 315f, h1),
                    StartRy = Mathf.Lerp(145f, 205f, h2),
                    Travel = Mathf.Lerp(145f, 275f, Hash01(i * 41 + 9)),
                    PhaseOffset = h1 * 0.14f,
                    BaseAlpha = Mathf.Lerp(0.66f, 0.94f, h2),
                    ColorSlot = i % 3
                });
            }

            for (int i = 0; i < OrbEmberCount; i++)
            {
                float h1 = Hash01(i * 23 + 7);
                float h2 = Hash01(i * 37 + 17);
                float h3 = Hash01(i * 53 + 21);
                float size = (i % 6 == 0) ? Mathf.Lerp(24f, 38f, h1) : Mathf.Lerp(9f, 21f, h2);
                float angle = (i * 2.399963f) + (h3 - 0.5f) * 0.35f;
                var el = CreateParticleElement(_particleOrbTex, size, size);
                _particleField.Add(el);
                _particles.Add(new ParticleNode
                {
                    Kind = ParticleKind.OrbEmber,
                    El = el,
                    BaseAngle = angle,
                    StartRx = Mathf.Lerp(280f, 445f, h1),
                    StartRy = Mathf.Lerp(175f, 285f, h2),
                    Travel = Mathf.Lerp(50f, 145f, h3),
                    RiseSpeed = Mathf.Lerp(32f, 88f, h2),
                    DriftAmp = Mathf.Lerp(14f, 32f, h1),
                    DriftFreq = Mathf.Lerp(1.1f, 2.4f, h3),
                    PhaseOffset = h3,
                    CycleSpeed = Mathf.Lerp(0.14f, 0.28f, h1),
                    BaseAlpha = (i % 6 == 0) ? Mathf.Lerp(0.32f, 0.48f, h2) : Mathf.Lerp(0.56f, 0.92f, h1),
                    ColorSlot = i % 3
                });
            }

            for (int i = 0; i < StarFlareCount; i++)
            {
                float h1 = Hash01(i * 29 + 43);
                float h2 = Hash01(i * 47 + 67);
                float size = Mathf.Lerp(20f, 44f, h1);
                float angle = (i / (float)StarFlareCount) * Mathf.PI * 2f + (h2 - 0.5f) * 0.30f;
                var el = CreateParticleElement(_particleStarTex, size, size);
                _particleField.Add(el);
                _particles.Add(new ParticleNode
                {
                    Kind = ParticleKind.StarFlare,
                    El = el,
                    BaseAngle = angle,
                    StartRx = Mathf.Lerp(335f, 500f, h1),
                    StartRy = Mathf.Lerp(210f, 315f, h2),
                    DriftAmp = Mathf.Lerp(8f, 18f, h2),
                    DriftFreq = Mathf.Lerp(0.75f, 1.40f, h1),
                    PhaseOffset = h2 * Mathf.PI * 2f,
                    CycleSpeed = Mathf.Lerp(1.4f, 2.6f, h1),
                    SpinSpeed = (i % 2 == 0 ? 1f : -1f) * Mathf.Lerp(6f, 18f, h2),
                    BaseAlpha = Mathf.Lerp(0.62f, 0.96f, h1),
                    ColorSlot = (i % 2 == 0) ? 2 : 1
                });
            }
        }

        private static VisualElement CreateParticleElement(Texture2D tex, float width, float height)
        {
            var el = new VisualElement { pickingMode = PickingMode.Ignore };
            el.AddToClassList("pd-pa-particle");
            el.style.width = width;
            el.style.height = height;
            el.style.left = -width * 0.5f;
            el.style.top = -height * 0.5f;
            if (tex != null)
                el.style.backgroundImage = new StyleBackground(tex);
            el.style.opacity = 0f;
            return el;
        }

        private void ApplyBackdropAuraAndParticlePalette(PotionActivationAlertPayload p)
        {
            bool isActivated = p == null || p.Status == PotionAlertStatus.Activated;
            Texture2D auraTex = isActivated ? _successAuraTex : _errorAuraTex;

            Color primary = p != null ? p.AccentColor : new Color(0.28f, 0.98f, 0.78f, 1f);
            Color secondary = isActivated
                ? new Color(1.00f, 0.87f, 0.48f, 1f)
                : new Color(1.00f, 0.68f, 0.30f, 1f);
            Color starlight = isActivated
                ? new Color(0.92f, 0.99f, 1.00f, 1f)
                : new Color(1.00f, 0.90f, 0.76f, 1f);

            if (_nebulaPrimary != null)
            {
                _nebulaPrimary.style.backgroundImage = auraTex != null ? new StyleBackground(auraTex) : StyleKeyword.None;
                _nebulaPrimary.style.unityBackgroundImageTintColor = Color.Lerp(Color.white, primary, 0.35f);
            }
            if (_nebulaSecondary != null)
            {
                _nebulaSecondary.style.backgroundImage = auraTex != null ? new StyleBackground(auraTex) : StyleKeyword.None;
                _nebulaSecondary.style.unityBackgroundImageTintColor = secondary;
            }
            if (_medallionAura != null)
            {
                if (_particleOrbTex != null)
                    _medallionAura.style.backgroundImage = new StyleBackground(_particleOrbTex);
                _medallionAura.style.unityBackgroundImageTintColor = primary;
            }

            for (int i = 0; i < _particles.Count; i++)
            {
                var node = _particles[i];
                Color c = node.ColorSlot == 0 ? primary : (node.ColorSlot == 1 ? secondary : starlight);
                node.El.style.unityBackgroundImageTintColor = c;
            }
        }

        private void StartVfxLoop()
        {
            if (!Application.isPlaying || PerformanceProfile.IsLowSpec || _scrim == null) return;
            if (_vfxTicker == null)
                _vfxTicker = _scrim.schedule.Execute(TickVfx).Every(33);
            else
                _vfxTicker.Resume();
        }

        private void StopVfxLoop()
        {
            _vfxTicker?.Pause();
        }

        private void TickVfx()
        {
            if (!_isOpen && !_isClosing) return;
            _vfxTime += 0.033f;
            UpdateAmbientVisuals(_vfxTime);

            // Atualiza contagem regressiva ao vivo no modal de "Já Ativa / Já Ativo" (poção, comida ou bebida)
            if (_isOpen && _activePayload != null && _activePayload.Status == PotionAlertStatus.AlreadyActive
                && (_trackedLiveBuff != null || _trackedLiveFoodBuff != null) && _timerPillLabel != null)
            {
                bool pt = LocalizationCatalog.IsPortuguese(GameSettingsManager.CurrentLanguage);
                float rem = _trackedLiveBuff != null ? _trackedLiveBuff.RemainingSeconds : _trackedLiveFoodBuff.RemainingSeconds;
                int secs = Math.Max(0, (int)Math.Ceiling(rem));
                _timerPillLabel.text = secs > 0
                    ? (pt ? $"◆  {FormatDurationCompact(secs)} restantes" : $"◆  {FormatDurationCompact(secs)} remaining")
                    : (pt ? "✓  Pronto para reutilizar!" : "✓  Ready to reuse!");
            }
        }

        private void UpdateAmbientVisuals(float t)
        {
            bool isActivated = _activePayload == null || _activePayload.Status == PotionAlertStatus.Activated;
            float entryPop = t < 0.50f ? Mathf.SmoothStep(0.82f, 1.03f, t / 0.50f) : 1f;

            if (_medallionAura != null)
            {
                float pulse = 1f + Mathf.Sin(t * (isActivated ? 3.0f : 4.2f)) * 0.10f;
                _medallionAura.style.scale = new Scale(new Vector3(pulse, pulse, 1f));
                _medallionAura.style.opacity = 0.56f + Mathf.Sin(t * 3.0f) * 0.24f;
            }
            if (_potionIcon != null)
            {
                float pop = t < 0.32f
                    ? Mathf.Lerp(0.74f, 1.06f, t / 0.32f)
                    : 1f + Mathf.Sin(t * 2.4f) * 0.03f;
                _potionIcon.style.scale = new Scale(new Vector3(pop, pop, 1f));
            }

            if (_nebulaPrimary != null)
            {
                float sc = entryPop * (1.00f + 0.045f * Mathf.Sin(t * 1.15f));
                _nebulaPrimary.style.scale = new Scale(new Vector3(sc, sc, 1f));
                _nebulaPrimary.style.rotate = new Rotate(Angle.Degrees(t * (isActivated ? 1.5f : -1.2f)));
                _nebulaPrimary.style.opacity = (0.84f + 0.12f * Mathf.Sin(t * 1.5f)) * Mathf.Clamp01(t / 0.26f + 0.35f);
            }
            if (_nebulaSecondary != null)
            {
                float sc2 = entryPop * (1.03f + 0.055f * Mathf.Cos(t * 0.92f));
                _nebulaSecondary.style.scale = new Scale(new Vector3(sc2, sc2, 1f));
                _nebulaSecondary.style.rotate = new Rotate(Angle.Degrees(180f - t * (isActivated ? 1.1f : -0.9f)));
                _nebulaSecondary.style.opacity = (0.34f + 0.14f * Mathf.Sin(t * 1.9f + 1.1f)) * Mathf.Clamp01(t / 0.32f + 0.25f);
            }

            for (int i = 0; i < _particles.Count; i++)
            {
                var p = _particles[i];
                if (p.Kind == ParticleKind.BurstStreak)
                {
                    float localT = t - p.PhaseOffset;
                    if (localT <= 0f || localT >= EntryBurstDuration)
                    {
                        p.El.style.opacity = 0f;
                        continue;
                    }
                    float u = Mathf.Clamp01(localT / EntryBurstDuration);
                    float easeOut = 1f - (1f - u) * (1f - u) * (1f - u);
                    float x = Mathf.Cos(p.BaseAngle) * (p.StartRx + p.Travel * easeOut);
                    float y = Mathf.Sin(p.BaseAngle) * (p.StartRy + p.Travel * 0.68f * easeOut);
                    float fadeIn = Mathf.Clamp01(u / 0.12f);
                    float fadeOut = 1f - Mathf.SmoothStep(0.32f, 1.0f, u);
                    float sx = Mathf.Lerp(1.22f, 0.38f, easeOut);
                    float sy = Mathf.Lerp(1.04f, 0.55f, easeOut);

                    p.El.style.translate = new Translate(x, y, 0f);
                    p.El.style.rotate = new Rotate(Angle.Degrees(p.BaseAngle * Mathf.Rad2Deg));
                    p.El.style.scale = new Scale(new Vector3(sx, sy, 1f));
                    p.El.style.opacity = p.BaseAlpha * fadeIn * fadeOut;
                }
                else if (p.Kind == ParticleKind.OrbEmber)
                {
                    float phase = Mathf.Repeat(t * p.CycleSpeed + p.PhaseOffset, 1f);
                    float outward = phase * p.Travel;
                    float sway = Mathf.Sin(t * p.DriftFreq + p.PhaseOffset * 9.42f) * p.DriftAmp;
                    float x = Mathf.Cos(p.BaseAngle) * (p.StartRx + outward) + sway;
                    float y = Mathf.Sin(p.BaseAngle) * (p.StartRy + outward * 0.62f) - phase * p.RiseSpeed;
                    float lifeFade = Mathf.Sin(phase * Mathf.PI);
                    float twinkle = 0.72f + 0.28f * Mathf.Sin(t * (p.DriftFreq * 2.4f) + i);
                    float sc = Mathf.Lerp(0.62f, 1.12f, lifeFade);

                    p.El.style.translate = new Translate(x, y, 0f);
                    p.El.style.scale = new Scale(new Vector3(sc, sc, 1f));
                    p.El.style.opacity = p.BaseAlpha * lifeFade * twinkle;
                }
                else
                {
                    float angle = p.BaseAngle + t * (isActivated ? 0.036f : -0.028f);
                    float driftX = Mathf.Cos(t * p.DriftFreq + p.PhaseOffset) * p.DriftAmp;
                    float driftY = Mathf.Sin(t * p.DriftFreq * 0.85f + p.PhaseOffset) * p.DriftAmp;
                    float x = Mathf.Cos(angle) * p.StartRx + driftX;
                    float y = Mathf.Sin(angle) * p.StartRy + driftY;
                    float twinkle = 0.5f + 0.5f * Mathf.Sin(t * p.CycleSpeed + p.PhaseOffset);
                    float sharpTwinkle = twinkle * twinkle;
                    float sc = 0.55f + 0.65f * sharpTwinkle;

                    p.El.style.translate = new Translate(x, y, 0f);
                    p.El.style.rotate = new Rotate(Angle.Degrees(t * p.SpinSpeed + p.PhaseOffset * 20f));
                    p.El.style.scale = new Scale(new Vector3(sc, sc, 1f));
                    p.El.style.opacity = p.BaseAlpha * (0.20f + 0.80f * sharpTwinkle);
                }
            }
        }

        // =========================================================================
        // UTILITÁRIOS DE FORMATAÇÃO E COR
        // =========================================================================

        public static string FormatCategoryLabel(PotionBuffCategory category, bool pt)
        {
            switch (category)
            {
                case PotionBuffCategory.VitalityRegen:      return pt ? "REGENERAÇÃO DE VIDA" : "VITALITY REGEN";
                case PotionBuffCategory.ManaRegen:          return pt ? "REGENERAÇÃO DE MANA" : "MANA REGEN";
                case PotionBuffCategory.OffensivePhysical:  return pt ? "FÚRIA OFENSIVA" : "PHYSICAL FURY";
                case PotionBuffCategory.OffensiveMagical:   return pt ? "FOCO ARCANO" : "ARCANE FOCUS";
                case PotionBuffCategory.DefensiveGuard:     return pt ? "GUARDA DEFENSIVA" : "DEFENSIVE GUARD";
                case PotionBuffCategory.AgilityHaste:       return pt ? "REFLEXO & ACELERAÇÃO" : "AGILITY & HASTE";
                case PotionBuffCategory.PrecisionCritical:  return pt ? "PRECISÃO & CRÍTICO" : "PRECISION & CRIT";
                case PotionBuffCategory.StatusImmunity:     return pt ? "PURIFICAÇÃO & IMUNIDADE" : "CLEANSE & IMMUNITY";
                case PotionBuffCategory.ProgressionAndLoot: return pt ? "SABEDORIA & ESPÓLIO" : "WISDOM & LOOT";
                case PotionBuffCategory.CosmicElixir:       return pt ? "ELIXIR SUPREMO DE ANU" : "ANU COSMIC ELIXIR";
                default:                                    return pt ? "POÇÃO / CONSUMÍVEL" : "POTION / CONSUMABLE";
            }
        }

        public static string FormatDurationCompact(float totalSeconds)
        {
            int secs = Mathf.Max(1, Mathf.CeilToInt(totalSeconds));
            if (secs < 60) return $"{secs}s";
            int mins = secs / 60;
            int rem = secs % 60;
            return rem > 0 ? $"{mins}m {rem:00}s" : $"{mins} min";
        }

        private static Color ResolveCategoryAccentColor(PotionBuffCategory category, PotionAlertStatus status)
        {
            if (status == PotionAlertStatus.AlreadyActive)
                return new Color(1.00f, 0.36f, 0.24f, 1f);
            if (status == PotionAlertStatus.Unavailable)
                return new Color(0.98f, 0.74f, 0.26f, 1f);

            switch (category)
            {
                case PotionBuffCategory.ManaRegen:          return new Color(0.28f, 0.84f, 1.00f, 1f);
                case PotionBuffCategory.VitalityRegen:      return new Color(0.28f, 0.98f, 0.68f, 1f);
                case PotionBuffCategory.OffensivePhysical:  return new Color(1.00f, 0.56f, 0.24f, 1f);
                case PotionBuffCategory.OffensiveMagical:   return new Color(0.76f, 0.48f, 1.00f, 1f);
                case PotionBuffCategory.DefensiveGuard:     return new Color(0.46f, 0.82f, 1.00f, 1f);
                case PotionBuffCategory.AgilityHaste:       return new Color(0.32f, 0.98f, 0.90f, 1f);
                case PotionBuffCategory.PrecisionCritical:  return new Color(1.00f, 0.84f, 0.34f, 1f);
                case PotionBuffCategory.CosmicElixir:       return new Color(1.00f, 0.86f, 0.44f, 1f);
                default:                                    return new Color(0.30f, 0.98f, 0.78f, 1f);
            }
        }

        private static float Hash01(int seed)
        {
            unchecked
            {
                uint n = (uint)seed * 747796405u + 2891336453u;
                n = ((n >> ((int)((n >> 28) + 4u))) ^ n) * 277803737u;
                n = (n >> 22) ^ n;
                return (n & 0x00FFFFFFu) / 16777215f;
            }
        }
    }
}
