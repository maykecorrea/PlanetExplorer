using System;
using System.Collections.Generic;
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
    /// Forja Tática, Doca Espacial e Embaixada) usando Metais e Minerais
    /// (economia HARDCORE).
    /// </summary>
    [Serializable]
    public class BaseUpgradeManager
    {
        public int SiloLevel = 1;
        public int BarnLevel = 1;
        public int GreenhouseLevel = 0;
        public int ArmoryLabLevel = 1;
        public int WarpDockLevel = 1;
        public int PlanetaryShieldLevel = 0;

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
                    Name = "Embaixada & Radar Galáctico",
                    Summary = "Diplomacia contínua com facções (+Reputação diária) e alerta de invasões nos planetas.",
                    NameEn = "Embassy & Galactic Radar",
                    SummaryEn = "Ongoing faction diplomacy (+daily Reputation) and planetary invasion alerts.",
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

        public bool TryUpgrade(BaseModuleType module, InventorySystem inv, out string reason)
        {
            return TryUpgrade(module, inv, null, out reason);
        }

        public bool TryUpgrade(BaseModuleType module, InventorySystem inv, ResourceMineSystem resourceMine, out string reason)
        {
            GameLanguage lang = LocalizationCatalog.ActiveLanguage;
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
            if (!Catalog.TryGetValue(module, out var def))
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

            string modName = GetModuleDisplayName(module, lang);
            int curr = Math.Max(0, GetLevel(module));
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

            var (goldCost, metalsCost, organicCost, mineralsCost) = GetNextUpgradeCost(module);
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

            int nextLevel = curr + 1;
            SetLevel(module, nextLevel);

            if (module == BaseModuleType.Silo)
                inv.MaxSlots = Math.Max(inv.MaxSlots, 48 + (nextLevel - 1) * 12);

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
            return true;
        }

        /// <summary>Mapeia um predio do <see cref="BaseBuildingCatalog"/> para seu modulo de upgrade correspondente.</summary>
        public static BaseModuleType? GetUpgradeModuleForBuilding(string buildingId)
        {
            return TryGetUpgradeModuleForBuilding(buildingId, out var module) ? module : (BaseModuleType?)null;
        }

        public static bool TryGetUpgradeModuleForBuilding(string buildingId, out BaseModuleType module)
        {
            module = BaseModuleType.Silo;
            if (string.IsNullOrWhiteSpace(buildingId)) return false;
            switch (buildingId.Trim().ToLowerInvariant())
            {
                case "base_hub":
                case "planetary_mine":
                case "anu_bridge":
                    module = BaseModuleType.Silo;
                    return true;
                case "barn_building":
                    module = BaseModuleType.Barn;
                    return true;
                case "anu_astral_shrine":
                    module = BaseModuleType.Greenhouse;
                    return true;
                case "barracks_factory":
                case "anu_spire_tower":
                    module = BaseModuleType.ArmoryLab;
                    return true;
                case "hangar_building":
                case "starship_pad":
                case "anu_relay_beacon":
                    module = BaseModuleType.WarpDock;
                    return true;
                case "embassy_comms":
                case "anu_defense_turret":
                case "anu_wall_straight":
                case "anu_gatehouse":
                    module = BaseModuleType.PlanetaryShield;
                    return true;
                default:
                    return false;
            }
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

        public static string GetPrimaryBuildingIdForModule(BaseModuleType module)
        {
            switch (module)
            {
                case BaseModuleType.Silo: return BaseBuildingCatalog.HeadquartersId;
                case BaseModuleType.Barn: return "barn_building";
                case BaseModuleType.Greenhouse: return "anu_astral_shrine";
                case BaseModuleType.ArmoryLab: return "barracks_factory";
                case BaseModuleType.WarpDock: return "hangar_building";
                case BaseModuleType.PlanetaryShield: return "embassy_comms";
                default: return BaseBuildingCatalog.HeadquartersId;
            }
        }
    }
}
