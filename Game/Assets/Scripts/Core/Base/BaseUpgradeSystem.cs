using System;
using System.Collections.Generic;
using System.Globalization;
using PlanetDiscover.Core.Items;
using PlanetDiscover.Core.SquadBattle;

namespace PlanetDiscover.Core.Base
{
    public enum BaseModuleType
    {
        Silo = 0,
        Barn = 1,
        Greenhouse = 2,
        ArmoryLab = 3,
        WarpDock = 4,
        PlanetaryShield = 5
    }

    /// <summary>Ordem persistente em tempo real (UTC) de evolução de um módulo da base.</summary>
    [Serializable]
    public sealed class BaseModuleUpgradeOrder
    {
        public BaseModuleType Module;
        public int TargetLevel;
        public string StartedAtUtcIso = "";
        public string CompletesAtUtcIso = "";
        public float TotalSeconds;
        public float RemainingSeconds;
        public int PaidGold;
        public int PaidMetals;
        public int PaidOrganic;
        public int PaidMinerals;

        public float Progress01 =>
            TotalSeconds > 0f
            && !float.IsNaN(TotalSeconds)
            && !float.IsInfinity(TotalSeconds)
            && !float.IsNaN(RemainingSeconds)
            && !float.IsInfinity(RemainingSeconds)
                ? Math.Max(0f, Math.Min(1f, 1f - RemainingSeconds / TotalSeconds))
                : 0f;
    }

    /// <summary>Snapshot serializável dos níveis e timers ativos dos módulos da base.</summary>
    [Serializable]
    public sealed class BaseUpgradeSnapshot
    {
        public int SiloLevel = 1;
        public int BarnLevel = 1;
        public int GreenhouseLevel = 0;
        public int ArmoryLabLevel = 1;
        public int WarpDockLevel = 1;
        public int PlanetaryShieldLevel = 0;
        public List<BaseModuleUpgradeOrder> ActiveUpgrades = new List<BaseModuleUpgradeOrder>();
    }

    /// <summary>Contagem unificada de progresso da colônia (prédios nucleares vs. defesas/fortificações Drive).</summary>
    public readonly struct ColonyBuildProgress
    {
        public readonly int CoreBuilt;
        public readonly int CoreMax;
        public readonly int DefensesBuilt;
        public readonly int DefensesMax;
        public readonly int UniqueBuilt;
        public readonly int UniqueMax;
        public readonly int UniqueDefensesBuilt;
        public readonly int UniqueDefensesMax;

        public bool IsCoreComplete => CoreMax > 0 && CoreBuilt >= CoreMax;
        public int TotalBuilt => CoreBuilt + DefensesBuilt;
        public int TotalMax => CoreMax + DefensesMax;

        public ColonyBuildProgress(
            int coreBuilt,
            int coreMax,
            int defensesBuilt,
            int defensesMax,
            int uniqueBuilt,
            int uniqueMax,
            int uniqueDefensesBuilt,
            int uniqueDefensesMax)
        {
            CoreBuilt = coreBuilt;
            CoreMax = coreMax;
            DefensesBuilt = defensesBuilt;
            DefensesMax = defensesMax;
            UniqueBuilt = uniqueBuilt;
            UniqueMax = uniqueMax;
            UniqueDefensesBuilt = uniqueDefensesBuilt;
            UniqueDefensesMax = uniqueDefensesMax;
        }

        public string FormatSummary(bool preferPortuguese = false)
        {
            return FormatSummary(BaseUpgradeManager.ResolveLanguage(preferPortuguese));
        }

        public string FormatSummary(GameLanguage lang)
        {
            string pattern = BaseUpgradeManager.PickText(
                lang,
                "Core {0}/{1} · Defenses {2}/{3} · Unique {4}/{5}",
                "Núcleo {0}/{1} · Defesas {2}/{3} · Tipos {4}/{5}",
                "Núcleo {0}/{1} · Defesas {2}/{3} · Tipos {4}/{5}",
                "核心 {0}/{1} · 防御 {2}/{3} · 种类 {4}/{5}",
                "Noyau {0}/{1} · Défenses {2}/{3} · Types {4}/{5}",
                "Kern {0}/{1} · Verteidigung {2}/{3} · Arten {4}/{5}",
                "النواة {0}/{1} · الدفاعات {2}/{3} · الأنواع {4}/{5}");
            return string.Format(pattern, CoreBuilt, CoreMax, DefensesBuilt, DefensesMax, UniqueBuilt, UniqueMax);
        }
    }

    public class BaseModuleDefinition
    {
        public BaseModuleType Module;
        public string Name;
        public string Summary;
        public string NameEn;
        public string SummaryEn;
        public string NameLocKey;
        public string SummaryLocKey;
        public int MaxLevel = 5;
        public int BaseGoldCost;
        public int BaseMetalsCost;
        public int BaseOrganicCost;
        public int BaseMineralsCost;
    }

    /// <summary>
    /// Gerencia upgrades da Base Planetária e da Nave Espacial (Silo, Celeiro, Estufa,
    /// Forja Tática, Doca Espacial e Escudo Térmico da Nave-Mãe / Embaixada legada) usando Metais e Minerais
    /// (economia HARDCORE).
    /// </summary>
    [Serializable]
    public class BaseUpgradeManager
    {
        public const float CancelRefundRatio = 0.75f;

        public int SiloLevel = 1;
        public int BarnLevel = 1;
        public int GreenhouseLevel = 0;
        public int ArmoryLabLevel = 1;
        public int WarpDockLevel = 1;
        public int PlanetaryShieldLevel = 0;
        public List<BaseModuleUpgradeOrder> ActiveUpgrades = new List<BaseModuleUpgradeOrder>();

        [field: NonSerialized]
        public event Action<BaseModuleType, int> OnModuleUpgradeCompleted;

        public static readonly Dictionary<BaseModuleType, BaseModuleDefinition> Catalog =
            new Dictionary<BaseModuleType, BaseModuleDefinition>
            {
                [BaseModuleType.Silo] = new BaseModuleDefinition
                {
                    Module = BaseModuleType.Silo,
                    Name = "Silo & Hangar de Carga",
                    Summary = "Aumenta em +12 os slots do inventário por nível.",
                    NameEn = "Cargo Silo & Bay",
                    SummaryEn = "Increases inventory capacity by +12 slots per level.",
                    NameLocKey = "base_build.mod.silo.name",
                    SummaryLocKey = "base_build.mod.silo.summary",
                    BaseGoldCost = 280,
                    BaseMetalsCost = 8,
                    BaseOrganicCost = 0,
                    BaseMineralsCost = 4
                },
                [BaseModuleType.Barn] = new BaseModuleDefinition
                {
                    Module = BaseModuleType.Barn,
                    Name = "Celeiro Automatizado",
                    Summary = "Aumenta limite de animais (+2/nível) e ativa alimentador automático no Nv.2.",
                    NameEn = "Automated Barn",
                    SummaryEn = "Raises livestock cap (+2/level) and unlocks auto-feeder at Lv.2.",
                    NameLocKey = "base_build.mod.barn.name",
                    SummaryLocKey = "base_build.mod.barn.summary",
                    BaseGoldCost = 320,
                    BaseMetalsCost = 6,
                    BaseOrganicCost = 0,
                    BaseMineralsCost = 3
                },
                [BaseModuleType.Greenhouse] = new BaseModuleDefinition
                {
                    Module = BaseModuleType.Greenhouse,
                    Name = "Estufa Climática",
                    Summary = "Nv.1 ignora estação; Nv.2 ativa irrigadores automáticos na fazenda.",
                    NameEn = "Climate Greenhouse",
                    SummaryEn = "Lv.1 ignores seasons; Lv.2 enables automatic farm sprinklers.",
                    NameLocKey = "base_build.mod.greenhouse.name",
                    SummaryLocKey = "base_build.mod.greenhouse.summary",
                    BaseGoldCost = 380,
                    BaseMetalsCost = 5,
                    BaseOrganicCost = 0,
                    BaseMineralsCost = 6
                },
                [BaseModuleType.ArmoryLab] = new BaseModuleDefinition
                {
                    Module = BaseModuleType.ArmoryLab,
                    Name = "Forja & Lab Bio-Tático",
                    Summary = "Desbloqueia receitas raras e concede +2 ATK/MAG por nível ao esquadrão.",
                    NameEn = "Forge & Bio-Tactical Lab",
                    SummaryEn = "Unlocks rare recipes and grants +2 ATK/MAG per level to the squad.",
                    NameLocKey = "base_build.mod.armory_lab.name",
                    SummaryLocKey = "base_build.mod.armory_lab.summary",
                    BaseGoldCost = 400,
                    BaseMetalsCost = 10,
                    BaseOrganicCost = 0,
                    BaseMineralsCost = 8
                },
                [BaseModuleType.WarpDock] = new BaseModuleDefinition
                {
                    Module = BaseModuleType.WarpDock,
                    Name = "Doca Espacial & Comando de Frota",
                    Summary = "Constrói Naves Mãe, Transporte de Guerreiros e Naves de Recursos; amplia alcance de dobra.",
                    NameEn = "Space Dock & Fleet Command",
                    SummaryEn = "Builds Motherships, Troop Transports and Freighters; extends warp range.",
                    NameLocKey = "base_build.mod.warp_dock.name",
                    SummaryLocKey = "base_build.mod.warp_dock.summary",
                    BaseGoldCost = 500,
                    BaseMetalsCost = 14,
                    BaseOrganicCost = 0,
                    BaseMineralsCost = 12
                },
                [BaseModuleType.PlanetaryShield] = new BaseModuleDefinition
                {
                    Module = BaseModuleType.PlanetaryShield,
                    Name = "Escudo Planetário da Nave-Mãe",
                    Summary = "Subsistema térmico/orbital exclusivo da Nave-Mãe (protege contra chuva de meteoros e calor extremo; desacoplado da colônia).",
                    NameEn = "Mothership Planetary Shield",
                    SummaryEn = "Mothership-only thermal and orbital shield subsystem (decoupled from colony buildings).",
                    NameLocKey = "base_build.mod.planetary_shield.name",
                    SummaryLocKey = "base_build.mod.planetary_shield.summary",
                    BaseGoldCost = 450,
                    BaseMetalsCost = 8,
                    BaseOrganicCost = 0,
                    BaseMineralsCost = 10
                }
            };

        public int GetLevel(BaseModuleType module)
        {
            switch (module)
            {
                case BaseModuleType.Silo: return SiloLevel;
                case BaseModuleType.Barn: return BarnLevel;
                case BaseModuleType.Greenhouse: return GreenhouseLevel;
                case BaseModuleType.ArmoryLab: return ArmoryLabLevel;
                case BaseModuleType.WarpDock: return WarpDockLevel;
                case BaseModuleType.PlanetaryShield: return PlanetaryShieldLevel;
                default:
                    throw new ArgumentOutOfRangeException(nameof(module), module, "Módulo de base inválido.");
            }
        }

        private void SetLevel(BaseModuleType module, int value)
        {
            switch (module)
            {
                case BaseModuleType.Silo: SiloLevel = value; break;
                case BaseModuleType.Barn: BarnLevel = value; break;
                case BaseModuleType.Greenhouse: GreenhouseLevel = value; break;
                case BaseModuleType.ArmoryLab: ArmoryLabLevel = value; break;
                case BaseModuleType.WarpDock: WarpDockLevel = value; break;
                case BaseModuleType.PlanetaryShield: PlanetaryShieldLevel = value; break;
                default:
                    throw new ArgumentOutOfRangeException(nameof(module), module, "Módulo de base inválido.");
            }
        }

        public (int goldCost, int metalsCost, int organicCost, int mineralsCost) GetNextUpgradeCost(BaseModuleType module)
        {
            if (!Catalog.TryGetValue(module, out var def))
                return (0, 0, 0, 0);

            int curr = GetLevel(module);
            if (def.MaxLevel <= 0 || curr >= def.MaxLevel)
                return (0, 0, 0, 0);

            int nextFactor = Math.Max(1, curr + 1);
            return (
                def.BaseGoldCost * nextFactor,
                def.BaseMetalsCost * nextFactor,
                def.BaseOrganicCost * nextFactor,
                def.BaseMineralsCost * nextFactor
            );
        }

        public static float GetUpgradeDurationSeconds(int nextLevel)
        {
            int clamped = Math.Max(1, Math.Min(5, nextLevel));
            switch (clamped)
            {
                case 1: return 15f;
                case 2: return 25f;
                case 3: return 40f;
                case 4: return 65f;
                case 5: return 95f;
                default: return 95f;
            }
        }

        private void EnsureActiveUpgradesList()
        {
            if (ActiveUpgrades == null)
                ActiveUpgrades = new List<BaseModuleUpgradeOrder>();
        }

        private static bool TryParseUtcIso(string iso, out DateTime utcResult)
        {
            utcResult = default;
            if (string.IsNullOrWhiteSpace(iso)) return false;
            return DateTime.TryParse(
                iso.Trim(),
                CultureInfo.InvariantCulture,
                DateTimeStyles.AdjustToUniversal | DateTimeStyles.AssumeUniversal,
                out utcResult);
        }

        public BaseModuleUpgradeOrder GetActiveUpgrade(BaseModuleType module)
        {
            if (ActiveUpgrades == null) return null;
            for (int i = 0; i < ActiveUpgrades.Count; i++)
            {
                var order = ActiveUpgrades[i];
                if (order != null && order.Module == module)
                    return order;
            }
            return null;
        }

        public bool IsModuleUpgrading(BaseModuleType module) => GetActiveUpgrade(module) != null;

        private void RemoveActiveUpgrade(BaseModuleType module)
        {
            if (ActiveUpgrades == null) return;
            for (int i = ActiveUpgrades.Count - 1; i >= 0; i--)
            {
                var order = ActiveUpgrades[i];
                if (order == null || order.Module == module)
                    ActiveUpgrades.RemoveAt(i);
            }
        }

        public void SyncSiloInventoryCapacity(InventorySystem inv)
        {
            if (inv == null) return;
            int siloLv = Math.Max(1, SiloLevel);
            inv.MaxSlots = Math.Max(inv.MaxSlots, 48 + (siloLv - 1) * 12);
        }

        private bool ValidateAndCheckCost(
            BaseModuleType module,
            InventorySystem inv,
            ResourceMineSystem resourceMine,
            out BaseModuleDefinition def,
            out string modName,
            out int curr,
            out int goldCost,
            out int metalsCost,
            out int organicCost,
            out int mineralsCost,
            out GameLanguage lang,
            out string reason)
        {
            lang = LocalizationCatalog.ActiveLanguage;
            def = null;
            modName = module.ToString();
            curr = 0;
            goldCost = 0;
            metalsCost = 0;
            organicCost = 0;
            mineralsCost = 0;

            if (inv == null)
            {
                reason = PickText(
                    lang,
                    "Inventory unavailable.",
                    "Inventário indisponível.",
                    "Inventário indisponível.",
                    "背包不可用。",
                    "Inventaire indisponible.",
                    "Inventar nicht verfügbar.",
                    "المخزون غير متاح.");
                return false;
            }
            if (!Catalog.TryGetValue(module, out def))
            {
                reason = string.Format(
                    PickText(
                        lang,
                        "Invalid base module ({0}).",
                        "Módulo de base inválido ({0}).",
                        "Módulo de base inválido ({0}).",
                        "无效的基地模块（{0}）。",
                        "Module de base invalide ({0}).",
                        "Ungültiges Basismodul ({0}).",
                        "وحدة قاعدة غير صالحة ({0})."),
                    module);
                return false;
            }

            modName = GetModuleDisplayName(module, lang);
            curr = Math.Max(0, GetLevel(module));
            if (curr >= def.MaxLevel)
            {
                reason = string.Format(
                    PickText(
                        lang,
                        "{0} is already at maximum level ({1}).",
                        "{0} já está no nível máximo ({1}).",
                        "{0} já está no nível máximo ({1}).",
                        "{0} 已达最高等级（{1}）。",
                        "{0} est déjà au niveau maximum ({1}).",
                        "{0} ist bereits auf maximaler Stufe ({1}).",
                        "{0} بلغ بالفعل المستوى الأقصى ({1})."),
                    modName,
                    def.MaxLevel);
                return false;
            }

            (goldCost, metalsCost, organicCost, mineralsCost) = GetNextUpgradeCost(module);
            if (inv.Gold < goldCost)
            {
                reason = string.Format(
                    PickText(
                        lang,
                        "Insufficient SOB ({0:N0} SOB required).",
                        "SOB insuficientes ({0:N0} SOB necessários).",
                        "SOB insuficientes ({0:N0} SOB necessários).",
                        "主权币不足（需要 {0:N0} 主权币）。",
                        "SOB insuffisants ({0:N0} SOB requis).",
                        "Nicht genug SOB ({0:N0} SOB erforderlich).",
                        "عملة SOB غير كافية (مطلوب {0:N0} SOB)."),
                    goldCost);
                return false;
            }

            int haveMetals = resourceMine != null ? resourceMine.Metals : inv.GetCount("res_metals");
            int haveOrganic = organicCost > 0
                ? (resourceMine != null ? resourceMine.OrganicMatter : inv.GetCount("res_organic"))
                : 0;
            int haveMinerals = resourceMine != null ? resourceMine.Minerals : inv.GetCount("res_minerals");

            if (haveMetals < metalsCost || (organicCost > 0 && haveOrganic < organicCost) || haveMinerals < mineralsCost)
            {
                reason = organicCost > 0
                    ? string.Format(
                        PickText(
                            lang,
                            "Insufficient resources for {0}: requires {1} Metals, {2} Organic Matter, {3} Minerals.",
                            "Recursos insuficientes para {0}: requer {1} Metais, {2} Mat. Orgânica, {3} Minerais.",
                            "Recursos insuficientes para {0}: requer {1} Metais, {2} Mat. Orgânica, {3} Minerais.",
                            "{0} 资源不足：需要 {1} 金属、{2} 有机质、{3} 矿物。",
                            "Ressources insuffisantes pour {0} : requis {1} métaux, {2} matière organique, {3} minéraux.",
                            "Nicht genug Ressourcen für {0}: benötigt {1} Metalle, {2} organische Materie, {3} Mineralien.",
                            "الموارد غير كافية لـ {0}: يتطلب {1} فلزات، {2} مادة عضوية، {3} معادن."),
                        modName,
                        metalsCost,
                        organicCost,
                        mineralsCost)
                    : string.Format(
                        PickText(
                            lang,
                            "Insufficient resources for {0}: requires {1} Metals, {2} Minerals.",
                            "Recursos insuficientes para {0}: requer {1} Metais, {2} Minerais.",
                            "Recursos insuficientes para {0}: requer {1} Metais, {2} Minerais.",
                            "{0} 资源不足：需要 {1} 金属、{2} 矿物。",
                            "Ressources insuffisantes pour {0} : requis {1} métaux, {2} minéraux.",
                            "Nicht genug Ressourcen für {0}: benötigt {1} Metalle, {2} Mineralien.",
                            "الموارد غير كافية لـ {0}: يتطلب {1} فلزات، {2} معادن."),
                        modName,
                        metalsCost,
                        mineralsCost);
                return false;
            }

            reason = "";
            return true;
        }

        private static void SpendCost(
            InventorySystem inv,
            ResourceMineSystem resourceMine,
            int goldCost,
            int metalsCost,
            int organicCost,
            int mineralsCost)
        {
            inv.Gold -= goldCost;
            if (resourceMine != null)
            {
                resourceMine.ConsumeResource(PlanetResourceType.Metals, metalsCost, inv);
                if (organicCost > 0)
                    resourceMine.ConsumeResource(PlanetResourceType.OrganicMatter, organicCost, inv);
                resourceMine.ConsumeResource(PlanetResourceType.Minerals, mineralsCost, inv);
            }
            else
            {
                inv.RemoveItem("res_metals", metalsCost);
                if (organicCost > 0)
                    inv.RemoveItem("res_organic", organicCost);
                inv.RemoveItem("res_minerals", mineralsCost);
            }
        }

        private static bool IsFinite(float v) => !float.IsNaN(v) && !float.IsInfinity(v);

        private static DateTime NormalizeUtc(DateTime d)
        {
            if (d == default) return DateTime.UtcNow;
            return d.Kind == DateTimeKind.Unspecified
                ? DateTime.SpecifyKind(d, DateTimeKind.Utc)
                : d.ToUniversalTime();
        }

        private static string FormatUpgradeInProgressMessage(BaseModuleType module, GameLanguage lang)
        {
            string busyName = GetModuleDisplayName(module, lang);
            return string.Format(
                PickText(
                    lang,
                    "{0} upgrade is already in progress.",
                    "Evolução de {0} já está em andamento.",
                    "Melhoria de {0} já está em curso.",
                    "{0} 正在升级中。",
                    "Amélioration de {0} déjà en cours.",
                    "Verbesserung von {0} läuft bereits.",
                    "ترقية {0} قيد التنفيذ بالفعل."),
                busyName);
        }

        public bool TryUpgrade(BaseModuleType module, InventorySystem inv, out string reason)
        {
            return TryUpgrade(module, inv, null, out reason);
        }

        public bool TryUpgrade(BaseModuleType module, InventorySystem inv, ResourceMineSystem resourceMine, out string reason)
        {
            GameLanguage activeLang = LocalizationCatalog.ActiveLanguage;
            if (Catalog.TryGetValue(module, out _) && IsModuleUpgrading(module))
            {
                reason = FormatUpgradeInProgressMessage(module, activeLang);
                return false;
            }

            if (!ValidateAndCheckCost(
                module, inv, resourceMine,
                out _, out string modName, out int curr,
                out int goldCost, out int metalsCost, out int organicCost, out int mineralsCost,
                out GameLanguage lang, out reason))
            {
                return false;
            }

            SpendCost(inv, resourceMine, goldCost, metalsCost, organicCost, mineralsCost);

            int nextLevel = curr + 1;
            SetLevel(module, nextLevel);
            var activeOrder = GetActiveUpgrade(module);
            if (activeOrder != null && activeOrder.TargetLevel <= nextLevel)
                RemoveActiveUpgrade(module);

            if (module == BaseModuleType.Silo)
                SyncSiloInventoryCapacity(inv);

            reason = string.Format(
                PickText(
                    lang,
                    "{0} upgraded to Level {1}!",
                    "{0} evoluído para Nível {1}!",
                    "{0} melhorado para Nível {1}!",
                    "{0} 已升级至 {1} 级！",
                    "{0} amélioré au niveau {1} !",
                    "{0} auf Stufe {1} verbessert!",
                    "تمت ترقية {0} إلى المستوى {1}!"),
                modName,
                nextLevel);
            OnModuleUpgradeCompleted?.Invoke(module, nextLevel);
            return true;
        }

        public bool TryStartUpgrade(BaseModuleType module, DateTime utcNow, InventorySystem inv, out string reason)
            => TryStartUpgrade(module, utcNow, inv, resourceMine: null, out _, out reason);

        public bool TryStartUpgrade(
            BaseModuleType module,
            DateTime utcNow,
            InventorySystem inv,
            ResourceMineSystem resourceMine,
            out string reason)
            => TryStartUpgrade(module, utcNow, inv, resourceMine, out _, out reason);

        public bool TryStartUpgrade(
            BaseModuleType module,
            DateTime utcNow,
            InventorySystem inv,
            ResourceMineSystem resourceMine,
            out BaseModuleUpgradeOrder startedOrder,
            out string reason)
        {
            startedOrder = null;
            GameLanguage lang = LocalizationCatalog.ActiveLanguage;
            if (Catalog.TryGetValue(module, out _) && IsModuleUpgrading(module))
            {
                reason = FormatUpgradeInProgressMessage(module, lang);
                return false;
            }

            if (!ValidateAndCheckCost(
                module, inv, resourceMine,
                out _, out string modName, out int curr,
                out int goldCost, out int metalsCost, out int organicCost, out int mineralsCost,
                out lang, out reason))
            {
                return false;
            }

            SpendCost(inv, resourceMine, goldCost, metalsCost, organicCost, mineralsCost);

            int nextLevel = curr + 1;
            float duration = GetUpgradeDurationSeconds(nextLevel);
            DateTime nowUtc = NormalizeUtc(utcNow);

            EnsureActiveUpgradesList();
            startedOrder = new BaseModuleUpgradeOrder
            {
                Module = module,
                TargetLevel = nextLevel,
                StartedAtUtcIso = nowUtc.ToString("O"),
                CompletesAtUtcIso = nowUtc.AddSeconds(duration).ToString("O"),
                TotalSeconds = duration,
                RemainingSeconds = duration,
                PaidGold = goldCost,
                PaidMetals = metalsCost,
                PaidOrganic = organicCost,
                PaidMinerals = mineralsCost
            };
            ActiveUpgrades.Add(startedOrder);

            reason = string.Format(
                PickText(
                    lang,
                    "Upgrading {0} to Level {1} ({2:0}s).",
                    "Evoluindo {0} para Nível {1} ({2:0}s).",
                    "A melhorar {0} para Nível {1} ({2:0}s).",
                    "正在将 {0} 升级至 {1} 级（{2:0}秒）。",
                    "Amélioration de {0} vers le niveau {1} ({2:0}s).",
                    "{0} wird auf Stufe {1} verbessert ({2:0}s).",
                    "جار ترقية {0} إلى المستوى {1} ({2:0}ث)."),
                modName,
                nextLevel,
                duration);
            return true;
        }

        public bool TryCancelUpgrade(
            BaseModuleType module,
            out BaseModuleUpgradeOrder canceled,
            out int refundGold,
            out int refundMetals,
            out int refundOrganic,
            out int refundMinerals)
            => TryCancelUpgradeCore(module, checkCompletesIso: false, default, out canceled, out refundGold, out refundMetals, out refundOrganic, out refundMinerals);

        public bool TryCancelUpgrade(
            BaseModuleType module,
            DateTime utcNow,
            out BaseModuleUpgradeOrder canceled,
            out int refundGold,
            out int refundMetals,
            out int refundOrganic,
            out int refundMinerals)
            => TryCancelUpgradeCore(module, checkCompletesIso: true, NormalizeUtc(utcNow), out canceled, out refundGold, out refundMetals, out refundOrganic, out refundMinerals);

        private bool TryCancelUpgradeCore(
            BaseModuleType module,
            bool checkCompletesIso,
            DateTime nowUtc,
            out BaseModuleUpgradeOrder canceled,
            out int refundGold,
            out int refundMetals,
            out int refundOrganic,
            out int refundMinerals)
        {
            canceled = null;
            refundGold = 0;
            refundMetals = 0;
            refundOrganic = 0;
            refundMinerals = 0;
            if (ActiveUpgrades == null || ActiveUpgrades.Count == 0) return false;

            BaseModuleUpgradeOrder primary = null;
            for (int i = 0; i < ActiveUpgrades.Count; i++)
            {
                var order = ActiveUpgrades[i];
                if (order == null || order.Module != module) continue;

                // Impede reembolso de 75% sobre upgrades ja concluidos/vencidos.
                if (!IsFinite(order.RemainingSeconds) || order.RemainingSeconds <= 0f)
                    return false;
                if (checkCompletesIso
                    && TryParseUtcIso(order.CompletesAtUtcIso, out var completesUtc)
                    && nowUtc >= completesUtc)
                {
                    return false;
                }

                if (primary == null)
                    primary = order;
            }

            if (primary == null) return false;

            canceled = primary;
            RemoveActiveUpgrade(module);
            refundGold = (int)Math.Floor(Math.Max(0, primary.PaidGold) * (double)CancelRefundRatio);
            refundMetals = (int)Math.Floor(Math.Max(0, primary.PaidMetals) * (double)CancelRefundRatio);
            refundOrganic = (int)Math.Floor(Math.Max(0, primary.PaidOrganic) * (double)CancelRefundRatio);
            refundMinerals = (int)Math.Floor(Math.Max(0, primary.PaidMinerals) * (double)CancelRefundRatio);
            return true;
        }

        public bool TickUpgrades(float dt, out List<BaseModuleType> completedModules)
            => TickUpgrades(dt, inv: null, out completedModules);

        public bool TickUpgrades(float dt, InventorySystem inv, out List<BaseModuleType> completedModules)
            => ProcessActiveUpgrades(DateTime.UtcNow, dt, refreshFromUtc: false, inv, out completedModules);

        public bool CatchUpOfflineUpgrades(DateTime utcNow, out List<BaseModuleType> completedModules)
            => CatchUpOfflineUpgrades(utcNow, inv: null, out completedModules);

        public bool CatchUpOfflineUpgrades(DateTime utcNow, InventorySystem inv, out List<BaseModuleType> completedModules)
        {
            DateTime nowUtc = NormalizeUtc(utcNow);
            return ProcessActiveUpgrades(nowUtc, dt: 0f, refreshFromUtc: true, inv, out completedModules);
        }

        private bool ProcessActiveUpgrades(
            DateTime nowUtc,
            float dt,
            bool refreshFromUtc,
            InventorySystem inv,
            out List<BaseModuleType> completedModules)
        {
            completedModules = new List<BaseModuleType>();
            if (ActiveUpgrades == null || ActiveUpgrades.Count == 0) return false;

            float safeDt = dt > 0f && IsFinite(dt) ? dt : 0f;
            List<(BaseModuleType module, int level)> completedEvents = null;

            for (int i = ActiveUpgrades.Count - 1; i >= 0; i--)
            {
                var order = ActiveUpgrades[i];
                if (order == null || !Enum.IsDefined(typeof(BaseModuleType), order.Module) || !Catalog.TryGetValue(order.Module, out var def))
                {
                    ActiveUpgrades.RemoveAt(i);
                    continue;
                }

                if (!IsFinite(order.TotalSeconds) || order.TotalSeconds <= 0f)
                    order.TotalSeconds = GetUpgradeDurationSeconds(order.TargetLevel);

                if (!IsFinite(order.RemainingSeconds) || order.RemainingSeconds < 0f)
                    order.RemainingSeconds = 0f;

                bool hasIso = TryParseUtcIso(order.CompletesAtUtcIso, out var completesUtc);
                if (!hasIso && TryParseUtcIso(order.StartedAtUtcIso, out var startedUtc))
                {
                    completesUtc = startedUtc.AddSeconds(order.TotalSeconds);
                    order.CompletesAtUtcIso = completesUtc.ToString("O");
                    hasIso = true;
                }

                if (refreshFromUtc)
                {
                    if (hasIso)
                    {
                        double utcRem = (completesUtc - nowUtc).TotalSeconds;
                        order.RemainingSeconds = utcRem <= 0d
                            ? 0f
                            : (float)Math.Min(order.TotalSeconds, utcRem);
                    }
                    else if (order.RemainingSeconds > 0f)
                    {
                        order.RemainingSeconds = Math.Min(order.TotalSeconds, order.RemainingSeconds);
                        order.CompletesAtUtcIso = nowUtc.AddSeconds(order.RemainingSeconds).ToString("O");
                    }
                }
                else
                {
                    float nextRem = Math.Max(0f, order.RemainingSeconds - safeDt);
                    if (hasIso)
                    {
                        double utcRem = Math.Max(0d, (completesUtc - nowUtc).TotalSeconds);
                        nextRem = (float)Math.Min(nextRem, utcRem);
                    }
                    order.RemainingSeconds = Math.Min(order.TotalSeconds, nextRem);
                }

                if (order.RemainingSeconds > 0f) continue;

                int maxLv = def.MaxLevel;
                int clampedTarget = Math.Max(GetLevel(order.Module), Math.Min(maxLv, order.TargetLevel));
                SetLevel(order.Module, clampedTarget);
                if (order.Module == BaseModuleType.Silo)
                    SyncSiloInventoryCapacity(inv);

                ActiveUpgrades.RemoveAt(i);
                completedModules.Add(order.Module);
                if (completedEvents == null) completedEvents = new List<(BaseModuleType, int)>();
                completedEvents.Add((order.Module, clampedTarget));
            }

            if (completedModules.Count > 1)
                completedModules.Reverse();

            if (completedEvents != null)
            {
                for (int i = completedEvents.Count - 1; i >= 0; i--)
                    OnModuleUpgradeCompleted?.Invoke(completedEvents[i].module, completedEvents[i].level);
            }

            return completedModules.Count > 0;
        }

        public BaseUpgradeSnapshot ExportSnapshot()
        {
            var snap = new BaseUpgradeSnapshot
            {
                SiloLevel = SiloLevel,
                BarnLevel = BarnLevel,
                GreenhouseLevel = GreenhouseLevel,
                ArmoryLabLevel = ArmoryLabLevel,
                WarpDockLevel = WarpDockLevel,
                PlanetaryShieldLevel = PlanetaryShieldLevel,
                ActiveUpgrades = new List<BaseModuleUpgradeOrder>()
            };

            if (ActiveUpgrades != null)
            {
                for (int i = 0; i < ActiveUpgrades.Count; i++)
                {
                    var o = ActiveUpgrades[i];
                    if (o == null) continue;
                    snap.ActiveUpgrades.Add(new BaseModuleUpgradeOrder
                    {
                        Module = o.Module,
                        TargetLevel = o.TargetLevel,
                        StartedAtUtcIso = o.StartedAtUtcIso ?? "",
                        CompletesAtUtcIso = o.CompletesAtUtcIso ?? "",
                        TotalSeconds = o.TotalSeconds,
                        RemainingSeconds = o.RemainingSeconds,
                        PaidGold = o.PaidGold,
                        PaidMetals = o.PaidMetals,
                        PaidOrganic = o.PaidOrganic,
                        PaidMinerals = o.PaidMinerals
                    });
                }
            }
            return snap;
        }

        public void ApplySnapshot(BaseUpgradeSnapshot snapshot)
        {
            if (snapshot == null) return;
            SiloLevel = Math.Max(1, snapshot.SiloLevel);
            BarnLevel = Math.Max(1, snapshot.BarnLevel);
            GreenhouseLevel = Math.Max(0, snapshot.GreenhouseLevel);
            ArmoryLabLevel = Math.Max(1, snapshot.ArmoryLabLevel);
            WarpDockLevel = Math.Max(1, snapshot.WarpDockLevel);
            PlanetaryShieldLevel = Math.Max(0, snapshot.PlanetaryShieldLevel);

            EnsureActiveUpgradesList();
            ActiveUpgrades.Clear();
            if (snapshot.ActiveUpgrades == null) return;

            for (int i = 0; i < snapshot.ActiveUpgrades.Count; i++)
            {
                var o = snapshot.ActiveUpgrades[i];
                if (o == null) continue;
                if (!Enum.IsDefined(typeof(BaseModuleType), o.Module) || !Catalog.TryGetValue(o.Module, out var def))
                    continue;
                int maxLv = def.MaxLevel;
                int currentLv = Math.Max(0, GetLevel(o.Module));
                if (o.TargetLevel <= currentLv || o.TargetLevel > maxLv) continue;
                if (IsModuleUpgrading(o.Module)) continue;

                float total = o.TotalSeconds > 0f && IsFinite(o.TotalSeconds)
                    ? o.TotalSeconds
                    : GetUpgradeDurationSeconds(o.TargetLevel);
                float rem = o.RemainingSeconds >= 0f && IsFinite(o.RemainingSeconds)
                    ? Math.Min(total, o.RemainingSeconds)
                    : total;

                ActiveUpgrades.Add(new BaseModuleUpgradeOrder
                {
                    Module = o.Module,
                    TargetLevel = o.TargetLevel,
                    StartedAtUtcIso = o.StartedAtUtcIso ?? "",
                    CompletesAtUtcIso = o.CompletesAtUtcIso ?? "",
                    TotalSeconds = total,
                    RemainingSeconds = rem,
                    PaidGold = Math.Max(0, o.PaidGold),
                    PaidMetals = Math.Max(0, o.PaidMetals),
                    PaidOrganic = Math.Max(0, o.PaidOrganic),
                    PaidMinerals = Math.Max(0, o.PaidMinerals)
                });
            }
        }

        /// <summary>Mapeia um prédio do <see cref="BaseBuildingCatalog"/> para seu módulo de upgrade (fonte única de verdade).</summary>
        public static BaseModuleType? GetUpgradeModuleForBuilding(string buildingId)
        {
            return BaseBuildingCatalog.GetUpgradeModuleForBuilding(buildingId);
        }

        public static bool TryGetUpgradeModuleForBuilding(string buildingId, out BaseModuleType module)
        {
            return BaseBuildingCatalog.TryGetUpgradeModuleForBuilding(buildingId, out module);
        }

        public static string GetModuleNameLocKey(BaseModuleType module)
        {
            return Catalog.TryGetValue(module, out var def) && !string.IsNullOrEmpty(def.NameLocKey)
                ? def.NameLocKey
                : $"base_build.mod.{module.ToString().ToLowerInvariant()}.name";
        }

        public static string GetModuleSummaryLocKey(BaseModuleType module)
        {
            return Catalog.TryGetValue(module, out var def) && !string.IsNullOrEmpty(def.SummaryLocKey)
                ? def.SummaryLocKey
                : $"base_build.mod.{module.ToString().ToLowerInvariant()}.summary";
        }

        internal static GameLanguage ResolveLanguage(bool preferPortuguese)
        {
            GameLanguage active = LocalizationCatalog.ActiveLanguage;
            if (preferPortuguese)
                return active == GameLanguage.PT ? GameLanguage.PT : GameLanguage.BR;
            return LocalizationCatalog.IsPortuguese(active) ? GameLanguage.EN : active;
        }

        internal static string PickText(
            GameLanguage lang,
            string en,
            string br,
            string pt,
            string ch,
            string fr,
            string al,
            string ar)
        {
            switch (lang)
            {
                case GameLanguage.EN: return en;
                case GameLanguage.BR: return br;
                case GameLanguage.PT: return pt;
                case GameLanguage.CH: return ch;
                case GameLanguage.FR: return fr;
                case GameLanguage.AL: return al;
                case GameLanguage.AR: return ar;
                default: return br;
            }
        }

        public static string GetModuleDisplayName(BaseModuleType module, GameLanguage lang)
        {
            if (!Catalog.TryGetValue(module, out var def)) return module.ToString();
            return ConquestLocalization.Get(lang, GetModuleNameLocKey(module), def.Name, def.NameEn);
        }

        public static string GetModuleSummary(BaseModuleType module, GameLanguage lang)
        {
            if (!Catalog.TryGetValue(module, out var def)) return string.Empty;
            return ConquestLocalization.Get(lang, GetModuleSummaryLocKey(module), def.Summary, def.SummaryEn);
        }

        public static string GetModuleDisplayName(BaseModuleType module, bool preferPortuguese)
        {
            return GetModuleDisplayName(module, ResolveLanguage(preferPortuguese));
        }

        public static string GetModuleSummary(BaseModuleType module, bool preferPortuguese)
        {
            return GetModuleSummary(module, ResolveLanguage(preferPortuguese));
        }

        /// <summary>
        /// Fonte única de progresso de construção da colônia (delega para <see cref="BaseBuildingCatalog.ComputeColonyBuildProgress(BaseFootprintGrid)"/>
        /// para que <c>BaseBuildModeController</c> e <c>PlanetConquestHudOverlay</c> nunca exibam totais contraditórios).
        /// </summary>
        public static ColonyBuildProgress ComputeColonyBuildProgress(BaseFootprintGrid footprint)
        {
            return BaseBuildingCatalog.ComputeColonyBuildProgress(footprint);
        }

        /// <summary>Delega para <see cref="BaseBuildingCatalog.GetPrimaryBuildingIdForModule"/> (fonte única de verdade).</summary>
        public static string GetPrimaryBuildingIdForModule(BaseModuleType module)
        {
            return BaseBuildingCatalog.GetPrimaryBuildingIdForModule(module);
        }
    }
}
