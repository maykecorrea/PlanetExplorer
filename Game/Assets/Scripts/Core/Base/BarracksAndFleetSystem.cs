using System;
using System.Collections.Generic;
using PlanetDiscover.Core.Combat;
using PlanetDiscover.Core.Cosmos;
using PlanetDiscover.Core.Items;
using PlanetDiscover.Core.Monsters;
using PlanetDiscover.Core.World;

namespace PlanetDiscover.Core.Base
{
    public enum StarshipClass
    {
        Mothership = 0,       // Nave Mãe: coloniza/abre posto de extração em outros planetas
        TroopTransport = 1,   // Nave de Transporte de Guerreiros: faz deploy de soldados nos planetas
        ResourceFreighter = 2 // Nave de Recursos: coleta os recursos dos planetas e traz para a Base Principal
    }

    [Serializable]
    public class TroopProductionOrder
    {
        public string OrderId;
        public TroopOriginKind Kind;
        public string UnitName;
        public float TotalSeconds;
        public float RemainingSeconds;
        public SporeMutationTrait Mutation = SporeMutationTrait.None;
        public string OriginPlanetId = BarracksAndFleetSystem.MainBasePlanetId;
    }

    [Serializable]
    public class ShipProductionOrder
    {
        public string OrderId;
        public StarshipClass Class;
        public string ShipName;
        public float TotalSeconds;
        public float RemainingSeconds;
        public string OriginPlanetId = BarracksAndFleetSystem.MainBasePlanetId;
    }

    [Serializable]
    public class StarshipInstance
    {
        public string ShipId;
        public string Name;
        public StarshipClass Class;
        public string CurrentPlanetId = "planet_terra_verde";
        public string TargetPlanetId;
        public float TravelSecondsRemaining;
        public int CargoMetals;
        public int CargoOrganic;
        public int CargoMinerals;
    }

    [Serializable]
    public class PlanetGarrisonState
    {
        public string PlanetId;
        public bool OutpostEstablished; // Aberto por uma Nave Mãe
        public List<string> DeployedUnitIds = new List<string>();
        public int ProtectingShipsCount;
        public int UnhauledMetals;
        public int UnhauledOrganic;
        public int UnhauledMinerals;
    }

    /// <summary>
    /// Gerencia o Quartel & Fábrica de Tropas (barracks_factory) com fila em tempo real,
    /// o Consumo Diário de Comida (+tropas = +comida/dia), e a Doca Espacial (starship_dock)
    /// com os 3 tipos de Naves (Nave Mãe, Nave de Transporte de Guerreiros e Nave de Recursos),
    /// além da defesa de planetas sem escudo ("coloca tropas ou perde!").
    /// </summary>
    [Serializable]
    public class BarracksAndFleetSystem
    {
        public const string MainBasePlanetId = "planet_terra_verde";
        public const int DefaultMaxSquadCap = 24;
        public const float MinFreighterTravelSeconds = 15f;

        public int BarracksLevel = 1;
        public int EmbassyLevel = 1;
        public int NextTroopSequence = 1;
        public int NextShipSequence = 3;

        public List<TroopProductionOrder> TroopQueue = new List<TroopProductionOrder>();
        public List<ShipProductionOrder> ShipQueue = new List<ShipProductionOrder>();
        public List<StarshipInstance> Fleet = new List<StarshipInstance>();
        public List<PlanetGarrisonState> Garrisons = new List<PlanetGarrisonState>();

        public BarracksAndFleetSystem()
        {
            // Base principal já começa estabelecida e com 1 Nave de Transporte + 1 Nave de Recursos (2 naves protegendo)
            Garrisons.Add(new PlanetGarrisonState
            {
                PlanetId = MainBasePlanetId,
                OutpostEstablished = true,
                ProtectingShipsCount = 2
            });

            Fleet.Add(new StarshipInstance
            {
                ShipId = "ship_transport_1",
                Name = Pick7(
                    "Valkyrie Transport I",
                    "Transporte Valquíria I",
                    "Transporte Valquíria I",
                    "瓦尔基里运输舰 I",
                    "Transport Valkyrie I",
                    "Walküren-Transporter I",
                    "ناقلة فالكيري I"),
                Class = StarshipClass.TroopTransport,
                CurrentPlanetId = MainBasePlanetId
            });

            Fleet.Add(new StarshipInstance
            {
                ShipId = "ship_freighter_1",
                Name = Pick7(
                    "Atlas Freighter I",
                    "Cargueiro Atlas I",
                    "Cargueiro Atlas I",
                    "阿特拉斯货舰 I",
                    "Cargo Atlas I",
                    "Atlas-Frachter I",
                    "سفينة شحن أطلس I"),
                Class = StarshipClass.ResourceFreighter,
                CurrentPlanetId = MainBasePlanetId
            });
        }

        private static string Pick7(string en, string br, string pt, string ch, string fr, string al, string ar)
        {
            switch (LocalizationCatalog.ActiveLanguage)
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

        private static string MainBaseLabel() => Pick7(
            "Main Base",
            "Base Principal",
            "Base Principal",
            "主基地",
            "Base principale",
            "Hauptbasis",
            "القاعدة الرئيسية");

        private static string InvalidTargetPlanetMessage() => Pick7(
            "Invalid destination planet.",
            "Planeta de destino inválido.",
            "Planeta de destino inválido.",
            "目标行星无效。",
            "Planète de destination invalide.",
            "Ungültiger Zielplanet.",
            "كوكب الوجهة غير صالح.");

        private static string GalacticDataUnavailableMessage() => Pick7(
            "Galactic data unavailable.",
            "Dados galácticos indisponíveis.",
            "Dados galácticos indisponíveis.",
            "星系数据不可用。",
            "Données galactiques indisponibles.",
            "Galaktische Daten nicht verfügbar.",
            "بيانات المجرة غير متوفرة.");

        private static string ResourcesOrInventoryUnavailableMessage() => Pick7(
            "Resources or inventory unavailable.",
            "Recursos ou inventário indisponíveis.",
            "Recursos ou inventário indisponíveis.",
            "资源或背包不可用。",
            "Ressources ou inventaire indisponibles.",
            "Ressourcen oder Inventar nicht verfügbar.",
            "الموارد أو الحقيبة غير متوفرة.");

        private static string FormatTroopOrigin(TroopOriginKind kind)
        {
            switch (kind)
            {
                case TroopOriginKind.BiologicalClone:
                    return Pick7(
                        "Biological Clone",
                        "Clone Biológico",
                        "Clone Biológico",
                        "生物克隆体",
                        "Clone biologique",
                        "Bio-Klon",
                        "استنساخ بيولوجي");
                case TroopOriginKind.MechUnit:
                    return Pick7(
                        "Combat Mech",
                        "Mecha de Combate",
                        "Mecha de Combate",
                        "战斗机甲",
                        "Mécha de combat",
                        "Kampf-Mech",
                        "آلي قتالي");
                case TroopOriginKind.SporeMutant:
                default:
                    return Pick7(
                        "Bio-Mutant",
                        "Bio-Mutante",
                        "Bio-Mutante",
                        "生化变异体",
                        "Bio-mutant",
                        "Bio-Mutant",
                        "متحول حيوي");
            }
        }

        private static string FormatSporeMutation(SporeMutationTrait trait)
        {
            switch (trait)
            {
                case SporeMutationTrait.ArmoredShell:
                    return Pick7(
                        "Armored Shell",
                        "Carapaça Blindada",
                        "Carapaça Blindada",
                        "装甲外壳",
                        "Carapace blindée",
                        "Gepanzerter Panzer",
                        "درع مصفح");
                case SporeMutationTrait.WingedJump:
                    return Pick7(
                        "Winged Jump",
                        "Salto Alado",
                        "Salto Alado",
                        "飞翼跃迁",
                        "Saut ailé",
                        "Flügelsprung",
                        "قفزة مجنحة");
                case SporeMutationTrait.ThermalSkin:
                    return Pick7(
                        "Thermal Skin",
                        "Pele Térmica",
                        "Pele Térmica",
                        "热能皮肤",
                        "Peau thermique",
                        "Thermohaut",
                        "جلد حراري");
                case SporeMutationTrait.ToxicGlands:
                    return Pick7(
                        "Toxic Glands",
                        "Glândulas Tóxicas",
                        "Glândulas Tóxicas",
                        "毒性腺体",
                        "Glandes toxiques",
                        "Giftdrüsen",
                        "غدد سامة");
                default:
                    return Pick7("None", "Nenhuma", "Nenhuma", "无", "Aucune", "Keine", "بلا");
            }
        }

        /// <summary>Sincroniza níveis de estrutura do Quartel e Embaixada com o BaseUpgradeManager (mínimo 1).</summary>
        public void SyncStructureLevels(BaseUpgradeManager upgrades)
        {
            if (upgrades == null) return;
            BarracksLevel = Math.Max(1, upgrades.ArmoryLabLevel);
            EmbassyLevel = Math.Max(1, upgrades.PlanetaryShieldLevel);
        }

        /// <summary>Sincroniza níveis explícitos de Quartel e Embaixada garantindo valor mínimo 1.</summary>
        public void SyncStructureLevels(int barracksLevel, int embassyLevel)
        {
            BarracksLevel = Math.Max(1, barracksLevel);
            EmbassyLevel = Math.Max(1, embassyLevel);
        }

        public static bool CanConstructBuildingsOnPlanet(string planetId)
            => CanConstructBuildingsOnPlanet(planetId, conquest: null);

        public static bool CanConstructBuildingsOnPlanet(string planetId, PlanetConquestManager conquest)
        {
            if (string.IsNullOrWhiteSpace(planetId)) return false;
            if (string.Equals(planetId, MainBasePlanetId, StringComparison.OrdinalIgnoreCase)) return true;
            return conquest != null && conquest.IsPlanetConquered(planetId);
        }

        public PlanetGarrisonState GetOrCreateGarrison(string planetId)
        {
            if (Garrisons == null) Garrisons = new List<PlanetGarrisonState>();
            var g = Garrisons.Find(x => x != null && string.Equals(x.PlanetId, planetId, StringComparison.OrdinalIgnoreCase));
            if (g == null)
            {
                g = new PlanetGarrisonState
                {
                    PlanetId = planetId,
                    OutpostEstablished = string.Equals(planetId, MainBasePlanetId, StringComparison.OrdinalIgnoreCase),
                    DeployedUnitIds = new List<string>()
                };
                Garrisons.Add(g);
            }
            if (g.DeployedUnitIds == null)
                g.DeployedUnitIds = new List<string>();
            return g;
        }

        private static string NormalizePlanetId(string planetId)
        {
            return string.IsNullOrWhiteSpace(planetId) ? MainBasePlanetId : planetId.Trim();
        }

        private void AdjustProtectingShips(string planetId, int delta)
        {
            if (string.IsNullOrWhiteSpace(planetId) || delta == 0) return;
            var g = GetOrCreateGarrison(planetId.Trim());
            g.ProtectingShipsCount = Math.Max(0, g.ProtectingShipsCount + delta);
        }

        /// <summary>Remove uma nave destruída/perdida da frota e decrementa a contagem de escolta do planeta onde estava estacionada.</summary>
        public bool RecordShipLoss(string shipId)
        {
            if (string.IsNullOrWhiteSpace(shipId) || Fleet == null) return false;
            int idx = Fleet.FindIndex(s => s != null && string.Equals(s.ShipId, shipId.Trim(), StringComparison.OrdinalIgnoreCase));
            if (idx < 0) return false;
            var lost = Fleet[idx];
            Fleet.RemoveAt(idx);
            if (lost.TravelSecondsRemaining <= 0f && string.IsNullOrWhiteSpace(lost.TargetPlanetId))
                AdjustProtectingShips(NormalizePlanetId(lost.CurrentPlanetId), -1);
            return true;
        }

        // --- CUSTO E FILA DO QUARTEL & FÁBRICA DE TROPAS (barracks_factory) [ECONOMIA HARDCORE] ---
        public static (int metals, int organic, int minerals, float buildSeconds, string label) GetTroopCost(TroopOriginKind kind)
        {
            switch (kind)
            {
                case TroopOriginKind.BiologicalClone:
                    // Tropas Biológicas / Clones Táticos (Gastam Matéria Orgânica + Minerais + Metais)
                    return (4, 12, 6, 45f, Pick7(
                        "Tactical Clone Soldier (Born equal -> Sword/Bow/Magic)",
                        "Soldado Clone Tático (Nascem iguais -> Espada/Arco/Magia)",
                        "Soldado Clone Tático (Nascem iguais -> Espada/Arco/Magia)",
                        "战术克隆士兵（初始一致 -> 剑/弓/魔法）",
                        "Soldat clone tactique (Base commune -> Épée/Arc/Magie)",
                        "Taktischer Klonsoldat (Gleich geboren -> Schwert/Bogen/Magie)",
                        "جندي استنساخ تكتيكي (متساوون عند الولادة -> سيف/قوس/سحر)"));
                case TroopOriginKind.MechUnit:
                    // Tropas Mecânicas / Mechas de Combate (Gastam Metais + Minerais)
                    return (18, 0, 10, 60f, Pick7(
                        "Heavy Combat Mech (Armor + Artillery)",
                        "Mecha de Combate Pesado (Blindagem + Artilharia)",
                        "Mecha de Combate Pesado (Blindagem + Artilharia)",
                        "重型战斗机甲（装甲 + 火炮）",
                        "Mécha de combat lourd (Blindage + Artillerie)",
                        "Schwerer Kampf-Mech (Panzerung + Artillerie)",
                        "آلي قتالي ثقيل (تدريع + مدفعية)"));
                case TroopOriginKind.SporeMutant:
                default:
                    // Criaturas Bio-Mutantes estilo Spore (Gastam muita Matéria Orgânica + Minerais)
                    return (0, 20, 6, 50f, Pick7(
                        "Bio-Mutant Creature (Spore Mutations)",
                        "Criatura Bio-Mutante (Mutações Spore)",
                        "Criatura Bio-Mutante (Mutações Spore)",
                        "生化变异生物（孢子变异）",
                        "Créature bio-mutante (Mutations Spore)",
                        "Bio-Mutanten-Kreatur (Sporen-Mutationen)",
                        "مخلوق متحول حيوياً (طفرات الأبواغ)"));
            }
        }

        public bool QueueTroopProduction(
            TroopOriginKind kind,
            string currentPlanetId,
            ResourceMineSystem resources,
            InventorySystem inv,
            Random rng,
            out string reason)
            => QueueTroopProduction(kind, currentPlanetId, resources, inv, rng, out reason, conquest: null);

        public bool QueueTroopProduction(
            TroopOriginKind kind,
            string currentPlanetId,
            ResourceMineSystem resources,
            InventorySystem inv,
            Random rng,
            out string reason,
            PlanetConquestManager conquest)
        {
            if (!CanConstructBuildingsOnPlanet(currentPlanetId, conquest))
            {
                reason = Pick7(
                    "Conquer this planet (or return to the Main Base) to train troops and build structures!",
                    "Conquiste este planeta (ou retorne à Base Principal) para produzir tropas e construir estruturas!",
                    "Conquiste este planeta (ou regresse à Base Principal) para produzir tropas e construir estruturas!",
                    "请先征服此行星（或返回主基地）以生产部队并建造设施！",
                    "Conquérez cette planète (ou retournez à la Base principale) pour produire des troupes et construire des structures !",
                    "Erobere diesen Planeten (oder kehre zur Hauptbasis zurück), um Truppen auszubilden und Gebäude zu errichten!",
                    "استولِ على هذا الكوكب (أو عد إلى القاعدة الرئيسية) لإنتاج القوات وبناء المنشآت!");
                return false;
            }
            if (resources == null || inv == null)
            {
                reason = ResourcesOrInventoryUnavailableMessage();
                return false;
            }
            if (TroopQueue == null) TroopQueue = new List<TroopProductionOrder>();

            var (metals, organic, minerals, seconds, label) = GetTroopCost(kind);
            if (resources.Metals < metals || resources.OrganicMatter < organic || resources.Minerals < minerals)
            {
                reason = Pick7(
                    $"Insufficient resources for {label}: requires {metals} Metals, {organic} Organic, {minerals} Minerals.",
                    $"Recursos insuficientes para {label}: requer {metals} Metais, {organic} Mat. Orgânica, {minerals} Minerais.",
                    $"Recursos insuficientes para {label}: requer {metals} Metais, {organic} Mat. Orgânica, {minerals} Minerais.",
                    $"{label} 资源不足：需要 {metals} 金属、{organic} 有机物、{minerals} 矿物。",
                    $"Ressources insuffisantes pour {label} : requis {metals} Métaux, {organic} Mat. organique, {minerals} Minéraux.",
                    $"Unzureichende Ressourcen für {label}: benötigt {metals} Metalle, {organic} Organisch, {minerals} Mineralien.",
                    $"موارد غير كافية لـ {label}: يتطلب {metals} فلزات، {organic} مواد عضوية، {minerals} معادن.");
                return false;
            }

            resources.ConsumeResource(PlanetResourceType.Metals, metals, inv);
            resources.ConsumeResource(PlanetResourceType.OrganicMatter, organic, inv);
            resources.ConsumeResource(PlanetResourceType.Minerals, minerals, inv);

            int effectiveBarracksLevel = Math.Max(1, BarracksLevel);
            float speedFactor = Math.Max(0.4f, 1.0f - (effectiveBarracksLevel - 1) * 0.12f);
            var mut = kind == TroopOriginKind.SporeMutant
                ? (SporeMutationTrait)(rng != null ? rng.Next(1, 5) : 1)
                : SporeMutationTrait.None;

            int minNext = Math.Max(1, TroopQueue.Count + 1);
            if (NextTroopSequence < minNext) NextTroopSequence = minNext;
            int num = NextTroopSequence++;

            string originPlanet = NormalizePlanetId(currentPlanetId);
            string mutLabel = mut != SporeMutationTrait.None ? FormatSporeMutation(mut) : string.Empty;
            var order = new TroopProductionOrder
            {
                OrderId = $"troop_ord_{Guid.NewGuid().ToString("N").Substring(0, 6)}",
                Kind = kind,
                UnitName = kind == TroopOriginKind.BiologicalClone
                    ? Pick7($"Recruit #{num}", $"Recruta #{num}", $"Recruta #{num}", $"新兵 #{num}", $"Recrue #{num}", $"Rekrut #{num}", $"مجند #{num}")
                    : kind == TroopOriginKind.MechUnit
                        ? Pick7($"Titan Mech-{num}", $"Mecha Titan-{num}", $"Mecha Titan-{num}", $"泰坦机甲-{num}", $"Mécha Titan-{num}", $"Titan-Mech-{num}", $"آلي تيتان-{num}")
                        : Pick7($"Bio-Mutant #{num} [{mutLabel}]", $"Bio-Mutante #{num} [{mutLabel}]", $"Bio-Mutante #{num} [{mutLabel}]", $"生化变异体 #{num} [{mutLabel}]", $"Bio-mutant #{num} [{mutLabel}]", $"Bio-Mutant #{num} [{mutLabel}]", $"متحول حيوي #{num} [{mutLabel}]"),
                TotalSeconds = seconds * speedFactor,
                RemainingSeconds = seconds * speedFactor,
                Mutation = mut,
                OriginPlanetId = originPlanet
            };
            TroopQueue.Add(order);
            reason = Pick7(
                $"Barracks: {order.UnitName} entered the production queue ({order.RemainingSeconds:0}s real time)!",
                $"Quartel: {order.UnitName} entrou na fila de produção ({order.RemainingSeconds:0}s em tempo real)!",
                $"Quartel: {order.UnitName} entrou na fila de produção ({order.RemainingSeconds:0}s em tempo real)!",
                $"兵营：{order.UnitName} 已加入生产队列（实时 {order.RemainingSeconds:0}秒）！",
                $"Caserne : {order.UnitName} ajouté à la file de production ({order.RemainingSeconds:0}s en temps réel) !",
                $"Kaserne: {order.UnitName} wurde in die Produktionswarteschlange eingereiht ({order.RemainingSeconds:0}s Echtzeit)!",
                $"الثكنة: دخل {order.UnitName} قائمة الإنتاج ({order.RemainingSeconds:0}ث بالوقت الفعلي)!");
            return true;
        }

        /// <summary>
        /// Avança a fila de produção de tropas em tempo real e cria as unidades prontas.
        /// Todos os soldados nascem iguais (Level 1, Colonist/Recruta, podendo escolher Espada, Arco ou Magia).
        /// </summary>
        public List<CombatUnitState> TickTroopProduction(float deltaSeconds, IList<CombatUnitState> playerSquad, out List<string> logs)
            => TickTroopProduction(deltaSeconds, playerSquad, out logs, DefaultMaxSquadCap);

        public List<CombatUnitState> TickTroopProduction(float deltaSeconds, IList<CombatUnitState> playerSquad, out List<string> logs, int maxSquadCap)
        {
            logs = new List<string>();
            var spawned = new List<CombatUnitState>();
            if (TroopQueue == null || TroopQueue.Count == 0 || playerSquad == null) return spawned;
            if (float.IsNaN(deltaSeconds) || float.IsInfinity(deltaSeconds) || deltaSeconds <= 0f) return spawned;

            int effectiveCap = maxSquadCap > 0 ? maxSquadCap : DefaultMaxSquadCap;
            float remainingDelta = deltaSeconds;
            int safety = 0;

            while (TroopQueue.Count > 0 && remainingDelta > 0f && safety++ < 1000)
            {
                var current = TroopQueue[0];
                if (current == null)
                {
                    TroopQueue.RemoveAt(0);
                    continue;
                }

                if (float.IsNaN(current.RemainingSeconds) || float.IsInfinity(current.RemainingSeconds) || current.RemainingSeconds < 0f)
                    current.RemainingSeconds = 0f;

                if (current.RemainingSeconds > remainingDelta)
                {
                    current.RemainingSeconds -= remainingDelta;
                    break;
                }

                remainingDelta -= Math.Max(0f, current.RemainingSeconds);
                current.RemainingSeconds = 0f;

                if (playerSquad.Count >= effectiveCap)
                {
                    logs.Add(Pick7(
                        $"BARRACKS: {current.UnitName} completed, waiting for a squad slot ({playerSquad.Count}/{effectiveCap}).",
                        $"QUARTEL: {current.UnitName} concluído, aguardando vaga no esquadrão ({playerSquad.Count}/{effectiveCap}).",
                        $"QUARTEL: {current.UnitName} concluído, a aguardar vaga no esquadrão ({playerSquad.Count}/{effectiveCap}).",
                        $"兵营：{current.UnitName} 已完成，等待小队空位（{playerSquad.Count}/{effectiveCap}）。",
                        $"CASERNE : {current.UnitName} terminé, en attente d'une place dans l'escouade ({playerSquad.Count}/{effectiveCap}).",
                        $"KASERNE: {current.UnitName} abgeschlossen, wartet auf freien Truppplatz ({playerSquad.Count}/{effectiveCap}).",
                        $"الثكنة: اكتمل {current.UnitName} وبانتظار مكان في الفرقة ({playerSquad.Count}/{effectiveCap})."));
                    break;
                }

                TroopQueue.RemoveAt(0);
                string originPlanet = NormalizePlanetId(current.OriginPlanetId);
                var unit = CreateEqualBaseTroop(current, playerSquad.Count + 1, playerSquad.Count, effectiveCap);
                if (unit == null)
                {
                    TroopQueue.Insert(0, current);
                    logs.Add(Pick7(
                        $"BARRACKS: {current.UnitName} waiting for a squad slot ({playerSquad.Count}/{effectiveCap}).",
                        $"QUARTEL: {current.UnitName} aguardando vaga no esquadrão ({playerSquad.Count}/{effectiveCap}).",
                        $"QUARTEL: {current.UnitName} a aguardar vaga no esquadrão ({playerSquad.Count}/{effectiveCap}).",
                        $"兵营：{current.UnitName} 等待小队空位（{playerSquad.Count}/{effectiveCap}）。",
                        $"CASERNE : {current.UnitName} en attente d'une place dans l'escouade ({playerSquad.Count}/{effectiveCap}).",
                        $"KASERNE: {current.UnitName} wartet auf freien Truppplatz ({playerSquad.Count}/{effectiveCap}).",
                        $"الثكنة: {current.UnitName} بانتظار مكان في الفرقة ({playerSquad.Count}/{effectiveCap})."));
                    break;
                }

                unit.AssignedPlanetId = originPlanet;
                playerSquad.Add(unit);
                var originGarrison = GetOrCreateGarrison(originPlanet);
                if (!ContainsUnitId(originGarrison.DeployedUnitIds, unit.UnitId))
                    originGarrison.DeployedUnitIds.Add(unit.UnitId);

                spawned.Add(unit);
                string destLabel = string.Equals(originPlanet, MainBasePlanetId, StringComparison.OrdinalIgnoreCase)
                    ? MainBaseLabel()
                    : originPlanet;
                string originLabel = FormatTroopOrigin(unit.OriginKind);
                logs.Add(Pick7(
                    $"BARRACKS: {unit.DisplayNameWithStars} ({originLabel}) completed and ready at {destLabel}!",
                    $"QUARTEL: {unit.DisplayNameWithStars} ({originLabel}) concluído e pronto em {destLabel}!",
                    $"QUARTEL: {unit.DisplayNameWithStars} ({originLabel}) concluído e pronto em {destLabel}!",
                    $"兵营：{unit.DisplayNameWithStars}（{originLabel}）已于 {destLabel} 就绪！",
                    $"CASERNE : {unit.DisplayNameWithStars} ({originLabel}) terminé et prêt à {destLabel} !",
                    $"KASERNE: {unit.DisplayNameWithStars} ({originLabel}) fertiggestellt und bereit in {destLabel}!",
                    $"الثكنة: اكتمل {unit.DisplayNameWithStars} ({originLabel}) وجاهز في {destLabel}!"));
            }

            return spawned;
        }

        private static bool IsFinite(float v) => !float.IsNaN(v) && !float.IsInfinity(v);

        private static bool ContainsUnitId(List<string> ids, string unitId)
        {
            if (ids == null || string.IsNullOrWhiteSpace(unitId)) return false;
            for (int i = 0; i < ids.Count; i++)
            {
                if (string.Equals(ids[i], unitId, StringComparison.OrdinalIgnoreCase))
                    return true;
            }
            return false;
        }

        private static void RemoveUnitIdIgnoreCase(List<string> ids, string unitId)
        {
            if (ids == null || string.IsNullOrWhiteSpace(unitId)) return;
            for (int i = ids.Count - 1; i >= 0; i--)
            {
                if (string.Equals(ids[i], unitId, StringComparison.OrdinalIgnoreCase))
                    ids.RemoveAt(i);
            }
        }

        public static CombatUnitState CreateEqualBaseTroop(TroopProductionOrder order, int squadIndex)
            => CreateEqualBaseTroop(order, squadIndex, Math.Max(0, squadIndex - 1), DefaultMaxSquadCap);

        public static CombatUnitState CreateEqualBaseTroop(TroopProductionOrder order, int squadIndex, int currentSquadCount, int maxSquadCap)
        {
            if (order == null) return null;
            int effectiveCap = maxSquadCap > 0 ? maxSquadCap : DefaultMaxSquadCap;
            if (currentSquadCount >= effectiveCap) return null;

            string originPlanet = NormalizePlanetId(order.OriginPlanetId);

            // Regra: "a classe n vai nascer fixa ao personagem, todos vao nascer iguais, porem ao decorrer das batalhas vc pode selecionar qual classe ele vai ter (espada, arco, magia)"
            var unit = new CombatUnitState
            {
                UnitId = $"troop_{Guid.NewGuid().ToString("N").Substring(0, 6)}",
                Name = order.UnitName,
                IsPlayerTeam = true,
                OriginKind = order.Kind,
                ActiveJob = JobType.Colonist,
                SecondaryJob = JobType.Colonist,
                Level = 1,
                BaseMaxHp = 110,
                CurrentHp = 110,
                BaseMaxMp = 40,
                CurrentMp = 40,
                BaseAtk = 18,
                BaseMag = 18,
                BaseDef = 12,
                BaseSpeed = 11,
                JobPoints = 100,
                AssignedPlanetId = originPlanet,
                Position = new World.TileCoord(-1 + (squadIndex % 3), 1),
                UnlockedSkillIds = new List<string> { "skill_basic_strike", "skill_revive_spark" }
            };

            if (order.Kind == TroopOriginKind.MechUnit)
            {
                unit.BonusFlatDef += 5;
                unit.BonusFlatAtk += 3;
            }
            else if (order.Kind == TroopOriginKind.SporeMutant)
            {
                if (order.Mutation == SporeMutationTrait.ArmoredShell) unit.BonusFlatDef += 5;
                else if (order.Mutation == SporeMutationTrait.WingedJump) unit.BonusJump += 2;
                else if (order.Mutation == SporeMutationTrait.ThermalSkin) unit.BonusFlatMag += 4;
                else if (order.Mutation == SporeMutationTrait.ToxicGlands) unit.BonusFlatAtk += 4;
            }

            unit.CurrentHp = unit.MaxHp;
            unit.CurrentMp = unit.MaxMp;
            unit.GetOrCreateJobProgress(JobType.Colonist).AvailableJp = unit.JobPoints;
            return unit;
        }

        // --- CONSUMO DIÁRIO DE COMIDA DAS TROPAS (+Tropas = +Comida por Dia) ---
        public int ComputeDailyFoodConsumption(IList<CombatUnitState> squad)
        {
            if (squad == null || squad.Count == 0) return 0;
            int aliveCount = 0;
            foreach (var u in squad)
            {
                if (u != null && u.IsAlive && !u.IsPermanentlyDead) aliveCount++;
            }
            return aliveCount; // 1 unidade de alimento/matéria orgânica por tropa viva por dia (0 se não houver tropas vivas)
        }

        public string ConsumeDailyTroopFood(IList<CombatUnitState> squad, InventorySystem inv, ResourceMineSystem resources)
        {
            if (squad == null || squad.Count == 0)
                return Pick7(
                    "Troop Supplies: no active troops to feed (0 consumed).",
                    "Suprimentos das Tropas: nenhuma tropa ativa para alimentar (0 consumidos).",
                    "Suprimentos das Tropas: nenhuma tropa ativa para alimentar (0 consumidos).",
                    "部队补给：当前无在编部队需要进食（消耗 0）。",
                    "Ravitaillement des troupes : aucune troupe active à nourrir (0 consommé).",
                    "Truppenversorgung: keine aktiven Truppen zu versorgen (0 verbraucht).",
                    "إمدادات القوات: لا توجد قوات نشطة لإطعامها (0 مستهلك).");

            int needed = ComputeDailyFoodConsumption(squad);
            if (needed <= 0)
                return Pick7(
                    "Troop Supplies: no living troops to feed (0 consumed).",
                    "Suprimentos das Tropas: nenhuma tropa viva para alimentar (0 consumidos).",
                    "Suprimentos das Tropas: nenhuma tropa viva para alimentar (0 consumidos).",
                    "部队补给：当前无存活部队需要进食（消耗 0）。",
                    "Ravitaillement des troupes : aucune troupe vivante à nourrir (0 consommé).",
                    "Truppenversorgung: keine lebenden Truppen zu versorgen (0 verbraucht).",
                    "إمدادات القوات: لا توجد قوات حية لإطعامها (0 مستهلك).");

            int remaining = needed;

            // Consome colheitas/rações/produtos ou Matéria Orgânica para alimentar as tropas
            string[] foodItems = { "crop_turnip", "crop_moonwheat", "crop_solarpepper", "crop_crystalberry", "prod_milk", "prod_egg", "item_animal_feed" };
            if (inv != null)
            {
                foreach (var itemId in foodItems)
                {
                    if (remaining <= 0) break;
                    int have = inv.GetCount(itemId);
                    if (have > 0)
                    {
                        int take = Math.Min(remaining, have);
                        inv.RemoveItem(itemId, take);
                        remaining -= take;
                    }
                }
            }

            if (remaining > 0 && resources != null && resources.OrganicMatter > 0)
            {
                int takeOrg = Math.Min(remaining, resources.OrganicMatter);
                resources.ConsumeResource(PlanetResourceType.OrganicMatter, takeOrg, inv);
                remaining -= takeOrg;
            }

            if (remaining > 0)
            {
                // Falta de comida enfraquece temporariamente apenas as tropas vivas afetadas/sem ração
                int fedRemaining = needed - remaining;
                int penalized = 0;
                foreach (var u in squad)
                {
                    if (u == null || !u.IsAlive || u.IsPermanentlyDead) continue;
                    if (fedRemaining > 0)
                    {
                        fedRemaining--;
                        continue;
                    }
                    u.CurrentHp = Math.Max(1, (int)(u.CurrentHp * 0.8f));
                    penalized++;
                }
                return Pick7(
                    $"SUPPLY ALERT: Short on food for {remaining} troop(s) (Daily consumption: {needed})! {penalized} unfed troop(s) lost 20% vigor.",
                    $"ALERTA DE SUPRIMENTOS: Faltou comida para {remaining} tropa(s) (Consumo diário: {needed})! {penalized} tropa(s) sem ração perderam 20% de vigor.",
                    $"ALERTA DE SUPRIMENTOS: Faltou comida para {remaining} tropa(s) (Consumo diário: {needed})! {penalized} tropa(s) sem ração perderam 20% de vigor.",
                    $"补给警报：{remaining} 支部队食物不足（每日消耗：{needed}）！{penalized} 支未进食部队损失了 20% 体力。",
                    $"ALERTE DE RAVITAILLEMENT : nourriture insuffisante pour {remaining} troupe(s) (Consommation quotidienne : {needed}) ! {penalized} troupe(s) sans ration ont perdu 20 % de vigueur.",
                    $"VERSORGUNGSALARM: Zu wenig Nahrung für {remaining} Truppe(n) (Täglicher Verbrauch: {needed})! {penalized} unversorgte Truppe(n) verloren 20 % Ausdauer.",
                    $"تنبيه إمدادات: نقص الغذاء لـ {remaining} من القوات (الاستهلاك اليومي: {needed})! فقدت {penalized} قوة غير مطعمة 20% من حيويتها.");
            }

            return Pick7(
                $"Troop Supplies: {needed} food units consumed by the army.",
                $"Suprimentos das Tropas: {needed} unidades de alimento consumidas pelo exército.",
                $"Suprimentos das Tropas: {needed} unidades de alimento consumidas pelo exército.",
                $"部队补给：军队消耗了 {needed} 单位食物。",
                $"Ravitaillement des troupes : {needed} unités de nourriture consommées par l'armée.",
                $"Truppenversorgung: {needed} Nahrungseinheiten von der Armee verbraucht.",
                $"إمدادات القوات: استهلك الجيش {needed} وحدة غذاء.");
        }

        // --- DOCA ESPACIAL: 3 TIPOS DE NAVES (Nave Mãe, Transporte de Guerreiros, Nave de Recursos) [HARDCORE + TEMPO SUPERIOR ÀS TROPAS] ---
        public static (int metals, int organic, int minerals, int gold, float buildSeconds, string label) GetShipBuildCost(StarshipClass shipClass)
        {
            switch (shipClass)
            {
                case StarshipClass.Mothership:
                    return (35, 0, 25, 900, 180f, Pick7(
                        "Mothership (Establishes Extraction Outpost on a Planet)",
                        "Nave Mãe (Estabelece Posto de Extração em Planeta)",
                        "Nave-Mãe (Estabelece Posto de Extração em Planeta)",
                        "母舰（在行星建立开采前哨）",
                        "Vaisseau-mère (Établit un avant-poste d'extraction sur une planète)",
                        "Mutterschiff (Errichtet Förderaußenposten auf einem Planeten)",
                        "السفينة الأم (تؤسس مركز استخراج على كوكب)"));
                case StarshipClass.TroopTransport:
                    return (20, 0, 12, 450, 120f, Pick7(
                        "Troop Transport (Deploys Warriors)",
                        "Nave de Transporte de Guerreiros (Deploy de Tropas)",
                        "Nave de Transporte de Guerreiros (Mobilização de Tropas)",
                        "运兵舰（部署作战部队）",
                        "Transport de troupes (Déploiement de guerriers)",
                        "Truppentransporter (Entsendet Krieger)",
                        "ناقلة الجنود (نشر القوات)"));
                case StarshipClass.ResourceFreighter:
                default:
                    return (15, 0, 10, 350, 90f, Pick7(
                        "Resource Freighter (Collects and Hauls Resources to Main Base)",
                        "Nave de Recursos (Coleta e Traz Recursos para a Base Principal)",
                        "Nave de Recursos (Recolhe e Traz Recursos para a Base Principal)",
                        "资源货舰（收集并将资源运回主基地）",
                        "Cargo de ressources (Collecte et ramène les ressources à la Base principale)",
                        "Ressourcenfrachter (Sammelt und liefert Ressourcen zur Hauptbasis)",
                        "سفينة شحن الموارد (تجمع وتنقل الموارد إلى القاعدة الرئيسية)"));
            }
        }

        public bool BuildStarship(
            StarshipClass shipClass,
            string currentPlanetId,
            ResourceMineSystem resources,
            InventorySystem inv,
            out string reason,
            int warpDockLevel = 1)
            => BuildStarship(shipClass, currentPlanetId, resources, inv, out reason, warpDockLevel, conquest: null);

        public bool BuildStarship(
            StarshipClass shipClass,
            string currentPlanetId,
            ResourceMineSystem resources,
            InventorySystem inv,
            out string reason,
            int warpDockLevel,
            PlanetConquestManager conquest)
        {
            if (!CanConstructBuildingsOnPlanet(currentPlanetId, conquest))
            {
                reason = Pick7(
                    "Ships can only be built at the Space Dock of the Main Base or a conquered colony!",
                    "Naves só podem ser construídas na Doca Espacial da Base Principal ou de uma colônia conquistada!",
                    "Naves só podem ser construídas na Doca Espacial da Base Principal ou de uma colónia conquistada!",
                    "星舰只能在主基地或已征服殖民地的星舰船坞建造！",
                    "Les vaisseaux ne peuvent être construits qu'au Quai spatial de la Base principale ou d'une colonie conquise !",
                    "Schiffe können nur im Raumdock der Hauptbasis oder einer eroberten Kolonie gebaut werden!",
                    "لا يمكن بناء السفن إلا في رصيف الفضاء بالقاعدة الرئيسية أو مستعمرة محتلة!");
                return false;
            }
            if (resources == null || inv == null)
            {
                reason = ResourcesOrInventoryUnavailableMessage();
                return false;
            }
            if (ShipQueue == null) ShipQueue = new List<ShipProductionOrder>();
            if (Fleet == null) Fleet = new List<StarshipInstance>();

            var (metals, organic, minerals, gold, buildSeconds, label) = GetShipBuildCost(shipClass);
            if (inv.Gold < gold)
            {
                reason = Pick7(
                    $"Insufficient SOB ({gold:N0} SOB required for {label}).",
                    $"SOB insuficientes ({gold:N0} SOB necessários para {label}).",
                    $"SOB insuficientes ({gold:N0} SOB necessários para {label}).",
                    $"主权币不足（{label} 需要 {gold:N0} 主权币）。",
                    $"SOB insuffisants ({gold:N0} SOB requis pour {label}).",
                    $"Unzureichende SOB ({gold:N0} SOB benötigt für {label}).",
                    $"عملة SOB غير كافية (يلزم {gold:N0} عملة SOB لـ {label}).");
                return false;
            }
            if (resources.Metals < metals || (organic > 0 && resources.OrganicMatter < organic) || resources.Minerals < minerals)
            {
                reason = Pick7(
                    $"Missing resources at the Space Dock: {metals} Metals, {minerals} Minerals.",
                    $"Faltam recursos na Doca Espacial: {metals} Metais, {minerals} Minerais.",
                    $"Faltam recursos na Doca Espacial: {metals} Metais, {minerals} Minerais.",
                    $"星舰船坞资源不足：需要 {metals} 金属、{minerals} 矿物。",
                    $"Ressources manquantes au Quai spatial : {metals} Métaux, {minerals} Minéraux.",
                    $"Fehlende Ressourcen im Raumdock: {metals} Metalle, {minerals} Mineralien.",
                    $"نقص في موارد رصيف الفضاء: {metals} فلزات، {minerals} معادن.");
                return false;
            }

            inv.Gold -= gold;
            resources.ConsumeResource(PlanetResourceType.Metals, metals, inv);
            if (organic > 0)
                resources.ConsumeResource(PlanetResourceType.OrganicMatter, organic, inv);
            resources.ConsumeResource(PlanetResourceType.Minerals, minerals, inv);

            int effectiveWarpDockLevel = Math.Max(1, warpDockLevel);
            float speedFactor = Math.Max(0.5f, 1.0f - (effectiveWarpDockLevel - 1) * 0.10f);
            int minNextShip = Math.Max(1, Fleet.Count + ShipQueue.Count + 1);
            if (NextShipSequence < minNextShip) NextShipSequence = minNextShip;
            int idx = NextShipSequence++;

            string originPlanet = NormalizePlanetId(currentPlanetId);
            var order = new ShipProductionOrder
            {
                OrderId = $"ship_ord_{Guid.NewGuid().ToString("N").Substring(0, 6)}",
                Class = shipClass,
                ShipName = shipClass == StarshipClass.Mothership
                    ? Pick7($"Colony Mothership-{idx}", $"Nave Mãe Colônia-{idx}", $"Nave-Mãe Colónia-{idx}", $"殖民母舰-{idx}", $"Vaisseau-mère Colonie-{idx}", $"Kolonie-Mutterschiff-{idx}", $"السفينة الأم المستعمرة-{idx}")
                    : shipClass == StarshipClass.TroopTransport
                        ? Pick7($"Tactical Transport-{idx}", $"Transporte Tático-{idx}", $"Transporte Tático-{idx}", $"战术运输舰-{idx}", $"Transport tactique-{idx}", $"Taktischer Transporter-{idx}", $"ناقلة تكتيكية-{idx}")
                        : Pick7($"Star Freighter-{idx}", $"Cargueiro Estelar-{idx}", $"Cargueiro Estelar-{idx}", $"星际货舰-{idx}", $"Cargo stellaire-{idx}", $"Sternenfrachter-{idx}", $"سفينة شحن نجمية-{idx}"),
                TotalSeconds = buildSeconds * speedFactor,
                RemainingSeconds = buildSeconds * speedFactor,
                OriginPlanetId = originPlanet
            };
            ShipQueue.Add(order);
            reason = Pick7(
                $"Space Dock: {order.ShipName} entered construction ({order.RemainingSeconds:0}s real time)!",
                $"Doca Espacial: {order.ShipName} entrou em construção ({order.RemainingSeconds:0}s em tempo real)!",
                $"Doca Espacial: {order.ShipName} entrou em construção ({order.RemainingSeconds:0}s em tempo real)!",
                $"星舰船坞：{order.ShipName} 已开始建造（实时 {order.RemainingSeconds:0}秒）！",
                $"Quai spatial : {order.ShipName} est en construction ({order.RemainingSeconds:0}s en temps réel) !",
                $"Raumdock: {order.ShipName} wird gebaut ({order.RemainingSeconds:0}s Echtzeit)!",
                $"رصيف الفضاء: بدأ بناء {order.ShipName} ({order.RemainingSeconds:0}ث بالوقت الفعلي)!");
            return true;
        }

        /// <summary>
        /// Avança a fila de construção de naves na Doca Espacial em tempo real.
        /// </summary>
        public List<StarshipInstance> TickShipProduction(float deltaSeconds, out List<string> logs)
        {
            logs = new List<string>();
            var built = new List<StarshipInstance>();
            if (ShipQueue == null || ShipQueue.Count == 0) return built;
            if (float.IsNaN(deltaSeconds) || float.IsInfinity(deltaSeconds) || deltaSeconds <= 0f) return built;
            if (Fleet == null) Fleet = new List<StarshipInstance>();

            float remainingDelta = deltaSeconds;
            int safety = 0;

            while (ShipQueue.Count > 0 && remainingDelta > 0f && safety++ < 1000)
            {
                var current = ShipQueue[0];
                if (current == null)
                {
                    ShipQueue.RemoveAt(0);
                    continue;
                }

                if (!IsFinite(current.RemainingSeconds) || current.RemainingSeconds < 0f)
                    current.RemainingSeconds = 0f;

                if (current.RemainingSeconds > remainingDelta)
                {
                    current.RemainingSeconds -= remainingDelta;
                    break;
                }

                remainingDelta -= Math.Max(0f, current.RemainingSeconds);
                current.RemainingSeconds = 0f;
                ShipQueue.RemoveAt(0);

                string originPlanet = NormalizePlanetId(current.OriginPlanetId);
                var ship = new StarshipInstance
                {
                    ShipId = $"ship_{Guid.NewGuid().ToString("N").Substring(0, 6)}",
                    Name = current.ShipName,
                    Class = current.Class,
                    CurrentPlanetId = originPlanet
                };
                Fleet.Add(ship);
                AdjustProtectingShips(originPlanet, +1);
                built.Add(ship);
                string destLabel = string.Equals(originPlanet, MainBasePlanetId, StringComparison.OrdinalIgnoreCase)
                    ? MainBaseLabel()
                    : originPlanet;
                logs.Add(Pick7(
                    $"SPACE DOCK: {ship.Name} completed and ready for launch at {destLabel}!",
                    $"DOCA ESPACIAL: {ship.Name} finalizada e pronta para decolagem em {destLabel}!",
                    $"DOCA ESPACIAL: {ship.Name} finalizada e pronta para descolagem em {destLabel}!",
                    $"星舰船坞：{ship.Name} 已建造完成，可于 {destLabel} 起飞！",
                    $"QUAI SPATIAL : {ship.Name} terminé et prêt au décollage à {destLabel} !",
                    $"RAUMDOCK: {ship.Name} fertiggestellt und startbereit in {destLabel}!",
                    $"رصيف الفضاء: اكتملت {ship.Name} وجاهزة للإقلاع في {destLabel}!"));
            }

            return built;
        }

        /// <summary>
        /// Envia uma Nave Mãe para estabelecer posto de mineração em outro planeta (consome combustível).
        /// </summary>
        public bool DeployMothershipToPlanet(string targetPlanetId, StarGalaxySystem galaxy, int warpDockLevel, out string reason)
        {
            if (string.IsNullOrWhiteSpace(targetPlanetId))
            {
                reason = InvalidTargetPlanetMessage();
                return false;
            }
            if (galaxy == null || galaxy.Ship == null)
            {
                reason = GalacticDataUnavailableMessage();
                return false;
            }

            string cleanTargetId = targetPlanetId.Trim();
            var to = galaxy.GetPlanetOrSecret(cleanTargetId);
            if (to == null)
            {
                reason = InvalidTargetPlanetMessage();
                return false;
            }

            var garrison = GetOrCreateGarrison(cleanTargetId);
            if (garrison.OutpostEstablished)
            {
                reason = Pick7(
                    "This planet already has an Extraction Outpost established by a Mothership.",
                    "Este planeta já possui um Posto de Extração estabelecido por uma Nave Mãe.",
                    "Este planeta já possui um Posto de Extração estabelecido por uma Nave-Mãe.",
                    "该行星已由母舰建立了开采前哨。",
                    "Cette planète possède déjà un avant-poste d'extraction établi par un vaisseau-mère.",
                    "Dieser Planet hat bereits einen von einem Mutterschiff errichteten Förderaußenposten.",
                    "يمتلك هذا الكوكب بالفعل مركز استخراج أسسته السفينة الأم.");
                return false;
            }

            if (Fleet == null || !Fleet.Exists(s => s != null && s.Class == StarshipClass.Mothership))
            {
                reason = Pick7(
                    "Build a Mothership at the Main Base Space Dock first!",
                    "Construa uma Nave Mãe na Doca Espacial da Base Principal primeiro!",
                    "Construa uma Nave-Mãe na Doca Espacial da Base Principal primeiro!",
                    "请先在主基地星舰船坞建造一艘母舰！",
                    "Construisez d'abord un vaisseau-mère au Quai spatial de la Base principale !",
                    "Baue zuerst ein Mutterschiff im Raumdock der Hauptbasis!",
                    "ابنِ سفينة أم في رصيف الفضاء بالقاعدة الرئيسية أولاً!");
                return false;
            }

            var mothership = Fleet.Find(s => s != null && s.Class == StarshipClass.Mothership
                && IsFinite(s.TravelSecondsRemaining) && s.TravelSecondsRemaining <= 0f
                && string.IsNullOrWhiteSpace(s.TargetPlanetId)
                && string.Equals(s.CurrentPlanetId, MainBasePlanetId, StringComparison.OrdinalIgnoreCase))
                ?? Fleet.Find(s => s != null && s.Class == StarshipClass.Mothership
                && IsFinite(s.TravelSecondsRemaining) && s.TravelSecondsRemaining <= 0f
                && string.IsNullOrWhiteSpace(s.TargetPlanetId));
            if (mothership == null)
            {
                reason = Pick7(
                    "No Mothership available right now (all are in transit).",
                    "Nenhuma Nave Mãe disponível no momento (todas estão em viagem).",
                    "Nenhuma Nave-Mãe disponível de momento (todas estão em viagem).",
                    "当前无可用母舰（均在航行中）。",
                    "Aucun vaisseau-mère disponible actuellement (tous sont en transit).",
                    "Derzeit ist kein Mutterschiff verfügbar (alle sind unterwegs).",
                    "لا توجد سفينة أم متاحة حالياً (جميعها في رحلة).");
                return false;
            }

            string launchOrigin = NormalizePlanetId(mothership.CurrentPlanetId);
            var from = galaxy.GetPlanetOrSecret(launchOrigin) ?? galaxy.GetPlanetOrSecret(MainBasePlanetId) ?? galaxy.GetCurrentPlanet();
            int effectiveWarpDockLevel = Math.Max(1, warpDockLevel);
            int fuelCost = galaxy.ComputeFuelCost(from, to, effectiveWarpDockLevel);
            if (galaxy.Ship.Fuel < fuelCost)
            {
                reason = Pick7(
                    $"Insufficient fuel for the Mothership ({fuelCost} required).",
                    $"Combustível insuficiente para a Nave Mãe ({fuelCost} necessários).",
                    $"Combustível insuficiente para a Nave-Mãe ({fuelCost} necessários).",
                    $"母舰燃料不足（需要 {fuelCost}）。",
                    $"Carburant insuffisant pour le vaisseau-mère ({fuelCost} requis).",
                    $"Unzureichender Treibstoff für das Mutterschiff ({fuelCost} benötigt).",
                    $"وقود غير كافٍ للسفينة الأم (يلزم {fuelCost}).");
                return false;
            }

            galaxy.Ship.Fuel -= fuelCost;
            if (!string.Equals(launchOrigin, cleanTargetId, StringComparison.OrdinalIgnoreCase))
            {
                AdjustProtectingShips(launchOrigin, -1);
                AdjustProtectingShips(cleanTargetId, +1);
            }
            mothership.CurrentPlanetId = cleanTargetId;
            garrison.OutpostEstablished = true;
            reason = Pick7(
                $"Mothership established an Extraction Outpost on {to.Name} (-{fuelCost} fuel)!",
                $"Nave Mãe estabeleceu Posto de Extração em {to.Name} (-{fuelCost} combustível)!",
                $"Nave-Mãe estabeleceu Posto de Extração em {to.Name} (-{fuelCost} combustível)!",
                $"母舰已在 {to.Name} 建立开采前哨（-{fuelCost} 燃料）！",
                $"Le vaisseau-mère a établi un avant-poste d'extraction sur {to.Name} (-{fuelCost} carburant) !",
                $"Mutterschiff hat einen Förderaußenposten auf {to.Name} errichtet (-{fuelCost} Treibstoff)!",
                $"أسست السفينة الأم مركز استخراج على {to.Name} (-{fuelCost} وقود)!");
            return true;
        }

        /// <summary>
        /// Usa a Nave de Transporte de Guerreiros para fazer o deploy de soldados em um planeta para protegê-lo (consome combustível).
        /// </summary>
        public bool DeployWarriorToPlanet(
            CombatUnitState unit,
            string targetPlanetId,
            StarGalaxySystem galaxy,
            int warpDockLevel,
            out string reason)
        {
            if (unit == null || !unit.IsAlive || unit.IsPermanentlyDead)
            {
                reason = Pick7(
                    "Warrior unavailable.",
                    "Guerreiro indisponível.",
                    "Guerreiro indisponível.",
                    "战士不可用。",
                    "Guerrier indisponible.",
                    "Krieger nicht verfügbar.",
                    "المحارب غير متاح.");
                return false;
            }
            if (unit.IsCurrentlyStudying)
            {
                reason = Pick7(
                    $"{unit.DisplayNameWithStars} is studying at the Academy ({unit.StudyHoursRemaining:0.#}h remaining) and cannot be deployed now.",
                    $"{unit.DisplayNameWithStars} está estudando na Academia ({unit.StudyHoursRemaining:0.#}h restantes) e não pode ser destacado agora.",
                    $"{unit.DisplayNameWithStars} está a estudar na Academia ({unit.StudyHoursRemaining:0.#}h restantes) e não pode ser destacado agora.",
                    $"{unit.DisplayNameWithStars} 正在学院学习（剩余 {unit.StudyHoursRemaining:0.#}小时），目前无法部署。",
                    $"{unit.DisplayNameWithStars} étudie à l'Académie ({unit.StudyHoursRemaining:0.#}h restantes) et ne peut pas être déployé maintenant.",
                    $"{unit.DisplayNameWithStars} studiert an der Akademie ({unit.StudyHoursRemaining:0.#} Std. verbleibend) und kann derzeit nicht entsandt werden.",
                    $"{unit.DisplayNameWithStars} يدرس في الأكاديمية (تبقى {unit.StudyHoursRemaining:0.#} ساعة) ولا يمكن نشره الآن.");
                return false;
            }
            if (unit.IsDowned)
            {
                reason = Pick7(
                    $"{unit.DisplayNameWithStars} is incapacitated and cannot be deployed now.",
                    $"{unit.DisplayNameWithStars} está incapacitado e não pode ser destacado agora.",
                    $"{unit.DisplayNameWithStars} está incapacitado e não pode ser destacado agora.",
                    $"{unit.DisplayNameWithStars} 已失去行动能力，目前无法部署。",
                    $"{unit.DisplayNameWithStars} est hors de combat et ne peut pas être déployé maintenant.",
                    $"{unit.DisplayNameWithStars} ist kampfunfähig und kann derzeit nicht entsandt werden.",
                    $"{unit.DisplayNameWithStars} عاجز عن القتال ولا يمكن نشره الآن.");
                return false;
            }
            if (string.IsNullOrWhiteSpace(targetPlanetId))
            {
                reason = InvalidTargetPlanetMessage();
                return false;
            }
            if (galaxy == null || galaxy.Ship == null)
            {
                reason = GalacticDataUnavailableMessage();
                return false;
            }

            string cleanTargetId = targetPlanetId.Trim();
            var to = galaxy.GetPlanetOrSecret(cleanTargetId);
            if (to == null)
            {
                reason = InvalidTargetPlanetMessage();
                return false;
            }

            if (Fleet == null || !Fleet.Exists(s => s != null && s.Class == StarshipClass.TroopTransport))
            {
                reason = Pick7(
                    "Requires a Troop Transport in the fleet!",
                    "Requer uma Nave de Transporte de Guerreiros na frota!",
                    "Requer uma Nave de Transporte de Guerreiros na frota!",
                    "舰队中需要一艘运兵舰！",
                    "Requiert un Transport de troupes dans la flotte !",
                    "Benötigt einen Truppentransporter in der Flotte!",
                    "يتطلب وجود ناقلة جنود في الأسطول!");
                return false;
            }

            if (string.Equals(unit.AssignedPlanetId, cleanTargetId, StringComparison.OrdinalIgnoreCase))
            {
                reason = Pick7(
                    $"{unit.DisplayNameWithStars} is already deployed on this planet.",
                    $"{unit.DisplayNameWithStars} já está destacado neste planeta.",
                    $"{unit.DisplayNameWithStars} já está destacado neste planeta.",
                    $"{unit.DisplayNameWithStars} 已部署在此行星。",
                    $"{unit.DisplayNameWithStars} est déjà déployé sur cette planète.",
                    $"{unit.DisplayNameWithStars} ist bereits auf diesem Planeten stationiert.",
                    $"{unit.DisplayNameWithStars} منشور بالفعل على هذا الكوكب.");
                return false;
            }

            string unitOrigin = NormalizePlanetId(unit.AssignedPlanetId);
            var transport = Fleet.Find(s => s != null && s.Class == StarshipClass.TroopTransport
                && IsFinite(s.TravelSecondsRemaining) && s.TravelSecondsRemaining <= 0f
                && string.IsNullOrWhiteSpace(s.TargetPlanetId)
                && string.Equals(s.CurrentPlanetId, unitOrigin, StringComparison.OrdinalIgnoreCase))
                ?? Fleet.Find(s => s != null && s.Class == StarshipClass.TroopTransport
                && IsFinite(s.TravelSecondsRemaining) && s.TravelSecondsRemaining <= 0f
                && string.IsNullOrWhiteSpace(s.TargetPlanetId)
                && string.Equals(s.CurrentPlanetId, MainBasePlanetId, StringComparison.OrdinalIgnoreCase))
                ?? Fleet.Find(s => s != null && s.Class == StarshipClass.TroopTransport
                && IsFinite(s.TravelSecondsRemaining) && s.TravelSecondsRemaining <= 0f
                && string.IsNullOrWhiteSpace(s.TargetPlanetId));
            if (transport == null)
            {
                reason = Pick7(
                    "All Troop Transports are currently in transit.",
                    "Todas as Naves de Transporte de Guerreiros estão em viagem no momento.",
                    "Todas as Naves de Transporte de Guerreiros estão em viagem de momento.",
                    "所有运兵舰当前均在航行中。",
                    "Tous les Transports de troupes sont actuellement en transit.",
                    "Alle Truppentransporter sind derzeit unterwegs.",
                    "جميع ناقلات الجنود في رحلة حالياً.");
                return false;
            }

            string transportOrigin = NormalizePlanetId(transport.CurrentPlanetId);
            var from = galaxy.GetPlanetOrSecret(transportOrigin) ?? galaxy.GetPlanetOrSecret(unitOrigin) ?? galaxy.GetCurrentPlanet();
            int effectiveWarpDockLevel = Math.Max(1, warpDockLevel);
            int fuelCost = Math.Max(1, galaxy.ComputeFuelCost(from, to, effectiveWarpDockLevel) / 2);
            if (galaxy.Ship.Fuel < fuelCost)
            {
                reason = Pick7(
                    $"Insufficient fuel for the Troop Transport ({fuelCost} required).",
                    $"Combustível insuficiente para o Transporte de Guerreiros ({fuelCost} necessários).",
                    $"Combustível insuficiente para o Transporte de Guerreiros ({fuelCost} necessários).",
                    $"运兵舰燃料不足（需要 {fuelCost}）。",
                    $"Carburant insuffisant pour le Transport de troupes ({fuelCost} requis).",
                    $"Unzureichender Treibstoff für den Truppentransporter ({fuelCost} benötigt).",
                    $"وقود غير كافٍ لناقلة الجنود (يلزم {fuelCost}).");
                return false;
            }

            galaxy.Ship.Fuel -= fuelCost;
            if (!string.IsNullOrEmpty(unit.AssignedPlanetId))
                RemoveUnitIdIgnoreCase(GetOrCreateGarrison(unitOrigin).DeployedUnitIds, unit.UnitId);

            unit.AssignedPlanetId = cleanTargetId;
            var targetGarrison = GetOrCreateGarrison(cleanTargetId);
            if (!ContainsUnitId(targetGarrison.DeployedUnitIds, unit.UnitId))
                targetGarrison.DeployedUnitIds.Add(unit.UnitId);

            if (!string.Equals(transportOrigin, cleanTargetId, StringComparison.OrdinalIgnoreCase))
            {
                AdjustProtectingShips(transportOrigin, -1);
                AdjustProtectingShips(cleanTargetId, +1);
            }
            transport.CurrentPlanetId = cleanTargetId;
            reason = Pick7(
                $"{transport.Name} deployed {unit.DisplayNameWithStars} to {to.Name} (-{fuelCost} fuel)!",
                $"{transport.Name} fez o deploy de {unit.DisplayNameWithStars} em {to.Name} (-{fuelCost} combustível)!",
                $"{transport.Name} destacou {unit.DisplayNameWithStars} em {to.Name} (-{fuelCost} combustível)!",
                $"{transport.Name} 已将 {unit.DisplayNameWithStars} 部署至 {to.Name}（-{fuelCost} 燃料）！",
                $"{transport.Name} a déployé {unit.DisplayNameWithStars} sur {to.Name} (-{fuelCost} carburant) !",
                $"{transport.Name} hat {unit.DisplayNameWithStars} auf {to.Name} abgesetzt (-{fuelCost} Treibstoff)!",
                $"قامت {transport.Name} بنشر {unit.DisplayNameWithStars} في {to.Name} (-{fuelCost} وقود)!");
            return true;
        }

        /// <summary>
        /// Despacha uma Nave de Recursos em viagem real até um posto/mina em outro planeta para coletar carga ainda não transportada
        /// (<c>Unhauled*</c>) e entregá-la na Base Principal via <see cref="TickResourceShipDispatches"/>.
        /// </summary>
        public bool DispatchResourceShipToCollect(
            string targetPlanetId,
            StarGalaxySystem galaxy,
            ResourceMineSystem resourceMine,
            InventorySystem inv,
            int warpDockLevel,
            out string reason)
        {
            if (string.IsNullOrWhiteSpace(targetPlanetId))
            {
                reason = InvalidTargetPlanetMessage();
                return false;
            }

            string cleanTargetId = targetPlanetId.Trim();
            if (string.Equals(cleanTargetId, MainBasePlanetId, StringComparison.OrdinalIgnoreCase))
            {
                reason = Pick7(
                    "Terra Nova's resources are already at the Main Base.",
                    "Os recursos de Terra Nova já estão na Base Principal.",
                    "Os recursos de Terra Nova já estão na Base Principal.",
                    "新地球的资源已位于主基地。",
                    "Les ressources de Terra Nova sont déjà à la Base principale.",
                    "Die Ressourcen von Terra Nova befinden sich bereits in der Hauptbasis.",
                    "موارد تيرا نوفا موجودة بالفعل في القاعدة الرئيسية.");
                return false;
            }
            if (galaxy == null || galaxy.Ship == null)
            {
                reason = GalacticDataUnavailableMessage();
                return false;
            }
            if (resourceMine == null)
            {
                reason = Pick7(
                    "Mining system unavailable.",
                    "Sistema de mineração indisponível.",
                    "Sistema de mineração indisponível.",
                    "采矿系统不可用。",
                    "Système minier indisponible.",
                    "Bergbausystem nicht verfügbar.",
                    "نظام التعدين غير متاح.");
                return false;
            }

            var planet = galaxy.GetPlanetOrSecret(cleanTargetId);
            if (planet == null)
            {
                reason = Pick7(
                    "Invalid planet for collection.",
                    "Planeta inválido para coleta.",
                    "Planeta inválido para recolha.",
                    "无法在此行星进行收集。",
                    "Planète invalide pour la collecte.",
                    "Ungültiger Planet zum Sammeln.",
                    "كوكب غير صالح للجمع.");
                return false;
            }

            var garrison = GetOrCreateGarrison(cleanTargetId);
            var existingMine = resourceMine.PlanetMines != null
                ? resourceMine.PlanetMines.Find(m => m != null && string.Equals(m.PlanetId, cleanTargetId, StringComparison.OrdinalIgnoreCase))
                : null;
            var workers = resourceMine.Workers != null ? resourceMine.GetWorkersOnPlanet(cleanTargetId) : null;
            bool hasValidMine = existingMine != null && (
                existingMine.StoredMetals > 0 ||
                existingMine.StoredOrganicMatter > 0 ||
                existingMine.StoredMinerals > 0 ||
                (workers != null && workers.Count > 0));
            if (!garrison.OutpostEstablished && !hasValidMine)
            {
                reason = Pick7(
                    $"Establish an Extraction Outpost (Mothership) or an active Mine on {planet.Name} before sending the Resource Freighter!",
                    $"Estabeleça um Posto de Extração (Nave Mãe) ou uma Mina ativa em {planet.Name} antes de enviar a Nave de Recursos!",
                    $"Estabeleça um Posto de Extração (Nave-Mãe) ou uma Mina ativa em {planet.Name} antes de enviar a Nave de Recursos!",
                    $"派遣资源货舰前，请先在 {planet.Name} 建立开采前哨（母舰）或启用矿场！",
                    $"Établissez un avant-poste d'extraction (vaisseau-mère) ou une mine active sur {planet.Name} avant d'envoyer le Cargo de ressources !",
                    $"Errichte einen Förderaußenposten (Mutterschiff) oder eine aktive Mine auf {planet.Name}, bevor du den Ressourcenfrachter entsendest!",
                    $"أسس مركز استخراج (السفينة الأم) أو منجماً نشطاً على {planet.Name} قبل إرسال سفينة شحن الموارد!");
                return false;
            }

            if (Fleet == null || !Fleet.Exists(s => s != null && s.Class == StarshipClass.ResourceFreighter))
            {
                reason = Pick7(
                    "Requires a Resource Freighter in the fleet!",
                    "Requer uma Nave de Recursos na frota!",
                    "Requer uma Nave de Recursos na frota!",
                    "舰队中需要一艘资源货舰！",
                    "Requiert un Cargo de ressources dans la flotte !",
                    "Benötigt einen Ressourcenfrachter in der Flotte!",
                    "يتطلب وجود سفينة شحن موارد في الأسطول!");
                return false;
            }

            var freighter = Fleet.Find(s => s != null && s.Class == StarshipClass.ResourceFreighter
                && IsFinite(s.TravelSecondsRemaining) && s.TravelSecondsRemaining <= 0f
                && string.IsNullOrWhiteSpace(s.TargetPlanetId)
                && s.CargoMetals <= 0 && s.CargoOrganic <= 0 && s.CargoMinerals <= 0
                && string.Equals(s.CurrentPlanetId, MainBasePlanetId, StringComparison.OrdinalIgnoreCase))
                ?? Fleet.Find(s => s != null && s.Class == StarshipClass.ResourceFreighter
                && IsFinite(s.TravelSecondsRemaining) && s.TravelSecondsRemaining <= 0f
                && string.IsNullOrWhiteSpace(s.TargetPlanetId)
                && s.CargoMetals <= 0 && s.CargoOrganic <= 0 && s.CargoMinerals <= 0);
            if (freighter == null)
            {
                reason = Pick7(
                    "All Resource Freighters are already on collection runs! Wait for them to return.",
                    "Todas as Naves de Recursos já estão em viagem de coleta! Aguarde o retorno.",
                    "Todas as Naves de Recursos já estão em viagem de recolha! Aguarde o regresso.",
                    "所有资源货舰均在执行收集航行！请等待返航。",
                    "Tous les Cargos de ressources sont déjà en mission de collecte ! Attendez leur retour.",
                    "Alle Ressourcenfrachter sind bereits auf Sammelfahrt! Warte auf ihre Rückkehr.",
                    "جميع سفن شحن الموارد في رحلة جمع بالفعل! انتظر عودتها.");
                return false;
            }

            string launchOrigin = NormalizePlanetId(freighter.CurrentPlanetId);
            var from = galaxy.GetPlanetOrSecret(launchOrigin) ?? galaxy.GetPlanetOrSecret(MainBasePlanetId) ?? galaxy.GetCurrentPlanet();
            int effectiveWarpDockLevel = Math.Max(1, warpDockLevel);
            int fuelCost = Math.Max(1, galaxy.ComputeFuelCost(from, planet, effectiveWarpDockLevel) / 2);
            if (galaxy.Ship.Fuel < fuelCost)
            {
                reason = Pick7(
                    $"Insufficient fuel for the Resource Freighter ({fuelCost} required).",
                    $"Combustível insuficiente para a Nave de Recursos ({fuelCost} necessários).",
                    $"Combustível insuficiente para a Nave de Recursos ({fuelCost} necessários).",
                    $"资源货舰燃料不足（需要 {fuelCost}）。",
                    $"Carburant insuffisant pour le Cargo de ressources ({fuelCost} requis).",
                    $"Unzureichender Treibstoff für den Ressourcenfrachter ({fuelCost} benötigt).",
                    $"وقود غير كافٍ لسفينة شحن الموارد (يلزم {fuelCost}).");
                return false;
            }

            galaxy.Ship.Fuel -= fuelCost;

            int cargoMetals = 0;
            int cargoOrganic = 0;
            int cargoMinerals = 0;

            // Transporta somente carga ainda nao creditada globalmente (Unhauled*).
            // Stored* em PlanetaryMineState ja foi creditado no ResourceMine/InventorySystem por TickMining/RecordHarvesterDelivery;
            // re-carrega-lo aqui duplicaria recursos em 2x.
            if (garrison.UnhauledMetals > 0 || garrison.UnhauledOrganic > 0 || garrison.UnhauledMinerals > 0)
            {
                cargoMetals = Math.Max(0, garrison.UnhauledMetals);
                cargoOrganic = Math.Max(0, garrison.UnhauledOrganic);
                cargoMinerals = Math.Max(0, garrison.UnhauledMinerals);
                garrison.UnhauledMetals = 0;
                garrison.UnhauledOrganic = 0;
                garrison.UnhauledMinerals = 0;
            }

            float dist = from != null ? galaxy.DistanceBetween(from, planet) : 15f;
            float warpSpeedBonus = Math.Max(0.55f, 1.0f - (effectiveWarpDockLevel - 1) * 0.10f);
            float travelSeconds = Math.Max(MinFreighterTravelSeconds, (float)Math.Ceiling((MinFreighterTravelSeconds + dist * 1.5f) * warpSpeedBonus));

            AdjustProtectingShips(launchOrigin, -1);
            freighter.TargetPlanetId = cleanTargetId;
            freighter.TravelSecondsRemaining = travelSeconds;
            freighter.CargoMetals = cargoMetals;
            freighter.CargoOrganic = cargoOrganic;
            freighter.CargoMinerals = cargoMinerals;

            int cargoTotal = cargoMetals + cargoOrganic + cargoMinerals;
            reason = cargoTotal > 0
                ? Pick7(
                    $"{freighter.Name} departed for {planet.Name} with +{cargoTotal} cargo ({cargoMetals} Metals, {cargoOrganic} Organic, {cargoMinerals} Minerals), ETA {travelSeconds:0}s (-{fuelCost} fuel).",
                    $"{freighter.Name} partiu para {planet.Name} com +{cargoTotal} carga ({cargoMetals} Metais, {cargoOrganic} Mat. Orgânica, {cargoMinerals} Minerais) prevista para entrega em {travelSeconds:0}s (-{fuelCost} combustível).",
                    $"{freighter.Name} partiu para {planet.Name} com +{cargoTotal} carga ({cargoMetals} Metais, {cargoOrganic} Mat. Orgânica, {cargoMinerals} Minerais) prevista para entrega em {travelSeconds:0}s (-{fuelCost} combustível).",
                    $"{freighter.Name} 已启航前往 {planet.Name}，装载 +{cargoTotal} 货物（{cargoMetals} 金属、{cargoOrganic} 有机物、{cargoMinerals} 矿物），预计 {travelSeconds:0}秒 后送达（-{fuelCost} 燃料）。",
                    $"{freighter.Name} est parti vers {planet.Name} avec +{cargoTotal} cargaison ({cargoMetals} Métaux, {cargoOrganic} Mat. organique, {cargoMinerals} Minéraux), livraison prévue dans {travelSeconds:0}s (-{fuelCost} carburant).",
                    $"{freighter.Name} ist nach {planet.Name} mit +{cargoTotal} Fracht ({cargoMetals} Metalle, {cargoOrganic} Organisch, {cargoMinerals} Mineralien) aufgebrochen, Ankunft in {travelSeconds:0}s (-{fuelCost} Treibstoff).",
                    $"غادرت {freighter.Name} نحو {planet.Name} بحمولة +{cargoTotal} ({cargoMetals} فلزات، {cargoOrganic} مواد عضوية، {cargoMinerals} معادن)، الوصول المتوقع خلال {travelSeconds:0}ث (-{fuelCost} وقود).")
                : Pick7(
                    $"{freighter.Name} departed on a collection run to {planet.Name} (return in {travelSeconds:0}s, no cargo stored at the outpost yet, -{fuelCost} fuel).",
                    $"{freighter.Name} partiu em viagem de coleta para {planet.Name} (retorno em {travelSeconds:0}s, sem carga acumulada no posto ainda, -{fuelCost} combustível).",
                    $"{freighter.Name} partiu em viagem de recolha para {planet.Name} (regresso em {travelSeconds:0}s, sem carga acumulada no posto ainda, -{fuelCost} combustível).",
                    $"{freighter.Name} 已出发前往 {planet.Name} 收集资源（{travelSeconds:0}秒 后返航，前哨暂无积存货物，-{fuelCost} 燃料）。",
                    $"{freighter.Name} est parti collecter sur {planet.Name} (retour dans {travelSeconds:0}s, aucune cargaison stockée à l'avant-poste, -{fuelCost} carburant).",
                    $"{freighter.Name} ist zu einer Sammelfahrt nach {planet.Name} aufgebrochen (Rückkehr in {travelSeconds:0}s, noch keine Fracht am Außenposten, -{fuelCost} Treibstoff).",
                    $"غادرت {freighter.Name} في رحلة جمع إلى {planet.Name} (العودة خلال {travelSeconds:0}ث، لا توجد حمولة متراكمة في المركز بعد، -{fuelCost} وقود).");
            return true;
        }

        /// <summary>
        /// Avança viagens em andamento das Naves de Recursos e entrega a carga real na Base Principal ao chegar.
        /// </summary>
        public int TickResourceShipDispatches(
            float deltaSeconds,
            ResourceMineSystem resourceMine,
            InventorySystem inv,
            out List<string> logs)
        {
            logs = new List<string>();
            int totalDelivered = 0;
            if (Fleet == null || Fleet.Count == 0) return 0;
            if (!IsFinite(deltaSeconds) || deltaSeconds <= 0f) return 0;

            for (int i = 0; i < Fleet.Count; i++)
            {
                var ship = Fleet[i];
                if (ship == null || ship.Class != StarshipClass.ResourceFreighter)
                    continue;

                if (!IsFinite(ship.TravelSecondsRemaining) || ship.TravelSecondsRemaining < 0f)
                    ship.TravelSecondsRemaining = 0f;

                int metals = Math.Max(0, ship.CargoMetals);
                int organic = Math.Max(0, ship.CargoOrganic);
                int minerals = Math.Max(0, ship.CargoMinerals);
                int cargoTotal = metals + organic + minerals;
                bool hasPendingDispatch = ship.TravelSecondsRemaining > 0f || cargoTotal > 0 || !string.IsNullOrWhiteSpace(ship.TargetPlanetId);
                if (!hasPendingDispatch)
                    continue;

                if (ship.TravelSecondsRemaining > 0f)
                {
                    ship.TravelSecondsRemaining -= deltaSeconds;
                    if (ship.TravelSecondsRemaining > 0f)
                        continue;
                }

                if (cargoTotal > 0 && resourceMine == null)
                {
                    ship.TravelSecondsRemaining = 0f;
                    continue;
                }

                string originTarget = string.IsNullOrWhiteSpace(ship.TargetPlanetId) ? MainBasePlanetId : ship.TargetPlanetId;
                ship.TravelSecondsRemaining = 0f;
                ship.TargetPlanetId = null;
                ship.CurrentPlanetId = MainBasePlanetId;
                ship.CargoMetals = 0;
                ship.CargoOrganic = 0;
                ship.CargoMinerals = 0;
                AdjustProtectingShips(MainBasePlanetId, +1);

                if (cargoTotal > 0)
                {
                    if (metals > 0) resourceMine.AddResource(PlanetResourceType.Metals, metals, inv);
                    if (organic > 0) resourceMine.AddResource(PlanetResourceType.OrganicMatter, organic, inv);
                    if (minerals > 0) resourceMine.AddResource(PlanetResourceType.Minerals, minerals, inv);
                    totalDelivered += cargoTotal;
                    logs.Add(Pick7(
                        $"SPACE DOCK: {ship.Name} returned from {originTarget} and delivered +{metals} Metals, +{organic} Organic, +{minerals} Minerals to the Main Base!",
                        $"DOCA ESPACIAL: {ship.Name} retornou de {originTarget} e entregou +{metals} Metais, +{organic} Mat. Orgânica, +{minerals} Minerais na Base Principal!",
                        $"DOCA ESPACIAL: {ship.Name} regressou de {originTarget} e entregou +{metals} Metais, +{organic} Mat. Orgânica, +{minerals} Minerais na Base Principal!",
                        $"星舰船坞：{ship.Name} 已从 {originTarget} 返航，向主基地运送 +{metals} 金属、+{organic} 有机物、+{minerals} 矿物！",
                        $"QUAI SPATIAL : {ship.Name} est revenu de {originTarget} et a livré +{metals} Métaux, +{organic} Mat. organique, +{minerals} Minéraux à la Base principale !",
                        $"RAUMDOCK: {ship.Name} ist von {originTarget} zurückgekehrt und hat +{metals} Metalle, +{organic} Organisch, +{minerals} Mineralien an die Hauptbasis geliefert!",
                        $"رصيف الفضاء: عادت {ship.Name} من {originTarget} وسلّمت +{metals} فلزات، +{organic} مواد عضوية، +{minerals} معادن في القاعدة الرئيسية!"));
                }
                else
                {
                    logs.Add(Pick7(
                        $"SPACE DOCK: {ship.Name} returned from {originTarget} to the Main Base with no stored cargo to collect.",
                        $"DOCA ESPACIAL: {ship.Name} retornou de {originTarget} à Base Principal sem carga acumulada para coletar.",
                        $"DOCA ESPACIAL: {ship.Name} regressou de {originTarget} à Base Principal sem carga acumulada para recolher.",
                        $"星舰船坞：{ship.Name} 已从 {originTarget} 返回主基地，无积存货物可收集。",
                        $"QUAI SPATIAL : {ship.Name} est revenu de {originTarget} à la Base principale sans cargaison stockée à collecter.",
                        $"RAUMDOCK: {ship.Name} ist von {originTarget} ohne gesammelte Fracht zur Hauptbasis zurückgekehrt.",
                        $"رصيف الفضاء: عادت {ship.Name} من {originTarget} إلى القاعدة الرئيسية دون حمولة متراكمة للجمع."));
                }
            }

            return totalDelivered;
        }

        public static int GetFortificationDefenseContribution(string buildingId)
        {
            if (string.IsNullOrWhiteSpace(buildingId)) return 0;
            switch (buildingId.Trim().ToLowerInvariant())
            {
                case "anu_spire_tower": return 4;
                case "anu_defense_turret": return 2;
                case "anu_gatehouse": return 2;
                case "anu_wall_straight": return 1;
                default: return 0;
            }
        }

        public static float GetFortificationSiegeMitigationContribution(string buildingId)
        {
            if (string.IsNullOrWhiteSpace(buildingId)) return 0f;
            switch (buildingId.Trim().ToLowerInvariant())
            {
                case "anu_spire_tower": return 0.14f;
                case "anu_defense_turret": return 0.08f;
                case "anu_gatehouse": return 0.06f;
                case "anu_wall_straight": return 0.02f;
                default: return 0f;
            }
        }

        public static int ComputeFortificationDefensePower(BaseFootprintGrid footprint)
        {
            if (footprint == null || footprint.Buildings == null) return 0;
            int total = 0;
            for (int i = 0; i < footprint.Buildings.Count; i++)
                total += GetFortificationDefenseContribution(footprint.Buildings[i].BuildingId);
            return total;
        }

        public static int ComputeFortificationDefensePower(WorldGrid3D grid, BaseBuildZone zone = null)
        {
            if (grid == null) return 0;
            return ComputeFortificationDefensePower(BaseFootprintGrid.FromWorldGrid(grid, zone ?? BaseBuildZone.Expanded));
        }

        public static float ComputeFortificationSiegeMitigation(BaseFootprintGrid footprint)
        {
            if (footprint == null || footprint.Buildings == null) return 0f;
            float total = 0f;
            for (int i = 0; i < footprint.Buildings.Count; i++)
                total += GetFortificationSiegeMitigationContribution(footprint.Buildings[i].BuildingId);
            return Math.Max(0f, Math.Min(PlanetConquestManager.MaxDefenseSiegeMitigation, total));
        }

        public static float ComputeFortificationSiegeMitigation(WorldGrid3D grid, BaseBuildZone zone = null)
        {
            if (grid == null) return 0f;
            return ComputeFortificationSiegeMitigation(BaseFootprintGrid.FromWorldGrid(grid, zone ?? BaseBuildZone.Expanded));
        }

        private static WorldGrid3D ResolvePlanetGrid(IDictionary<string, WorldGrid3D> planetGrids, string planetId)
        {
            if (planetGrids == null || string.IsNullOrWhiteSpace(planetId)) return null;
            if (planetGrids.TryGetValue(planetId, out var direct)) return direct;
            foreach (var kv in planetGrids)
            {
                if (string.Equals(kv.Key, planetId, StringComparison.OrdinalIgnoreCase))
                    return kv.Value;
            }
            return null;
        }

        private PlanetGarrisonState FindGarrison(string planetId)
        {
            if (Garrisons == null || string.IsNullOrWhiteSpace(planetId)) return null;
            return Garrisons.Find(x => x != null && string.Equals(x.PlanetId, planetId, StringComparison.OrdinalIgnoreCase));
        }

        private int CountEligibleGarrisonDefenders(PlanetGarrisonState garrison, IList<CombatUnitState> allTroops)
        {
            if (garrison == null || garrison.DeployedUnitIds == null || allTroops == null) return 0;
            var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            int count = 0;
            for (int i = 0; i < garrison.DeployedUnitIds.Count; i++)
            {
                var uid = garrison.DeployedUnitIds[i];
                if (string.IsNullOrWhiteSpace(uid) || !seen.Add(uid)) continue;
                for (int j = 0; j < allTroops.Count; j++)
                {
                    var u = allTroops[j];
                    if (u != null && string.Equals(u.UnitId, uid, StringComparison.OrdinalIgnoreCase))
                    {
                        if (u.IsAlive && !u.IsPermanentlyDead && !u.IsCurrentlyStudying)
                            count++;
                        break;
                    }
                }
            }
            return count;
        }

        private int ComputeGarrisonDefensePower(PlanetGarrisonState garrison, IList<CombatUnitState> allTroops)
        {
            if (garrison == null) return 0;
            return Math.Max(0, garrison.ProtectingShipsCount) + CountEligibleGarrisonDefenders(garrison, allTroops) * 2;
        }

        public int ComputeColonyDefensePower(string planetId, IList<CombatUnitState> allTroops, BaseFootprintGrid footprint = null)
        {
            var garrison = FindGarrison(planetId);
            return ComputeGarrisonDefensePower(garrison, allTroops) + ComputeFortificationDefensePower(footprint);
        }

        public int ComputeColonyDefensePower(string planetId, IList<CombatUnitState> allTroops, WorldGrid3D planetGrid)
        {
            var garrison = FindGarrison(planetId);
            return ComputeGarrisonDefensePower(garrison, allTroops) + ComputeFortificationDefensePower(planetGrid, BaseBuildZone.Expanded);
        }

        /// <summary>
        /// Calcula a mitigação total da penalidade de cerco (0..MaxDefenseSiegeMitigation) combinando
        /// naves de escolta, guerreiros vivos destacados e fortificações construídas no Modo Base.
        /// </summary>
        public float ComputeColonySiegeMitigation(string planetId, IList<CombatUnitState> allTroops, BaseFootprintGrid footprint = null)
        {
            var garrison = FindGarrison(planetId);
            float mitigation = garrison != null
                ? Math.Max(0, garrison.ProtectingShipsCount) * 0.04f + CountEligibleGarrisonDefenders(garrison, allTroops) * 0.06f
                : 0f;
            mitigation += ComputeFortificationSiegeMitigation(footprint);
            return Math.Max(0f, Math.Min(PlanetConquestManager.MaxDefenseSiegeMitigation, mitigation));
        }

        public float ComputeColonySiegeMitigation(string planetId, IList<CombatUnitState> allTroops, WorldGrid3D planetGrid)
        {
            var fp = planetGrid != null ? BaseFootprintGrid.FromWorldGrid(planetGrid, BaseBuildZone.Expanded) : null;
            return ComputeColonySiegeMitigation(planetId, allTroops, fp);
        }

        /// <summary>
        /// Regra #8: "Sem escudo. Coloca tropas ou perde!"
        /// Avalia ataques de monstros/invasores aos planetas mineradores: se não houver tropas/naves/fortificações
        /// suficientes defendendo o planeta de acordo com a sua raridade, perde parte dos recursos e trabalhadores daquele planeta!
        /// </summary>
        public List<string> EvaluatePlanetaryDefenseWithoutShields(
            StarGalaxySystem galaxy,
            ResourceMineSystem resourceMine,
            InventorySystem inv,
            IList<CombatUnitState> allTroops)
            => EvaluatePlanetaryDefenseWithoutShields(galaxy, resourceMine, inv, allTroops, planetGrids: null);

        public List<string> EvaluatePlanetaryDefenseWithoutShields(
            StarGalaxySystem galaxy,
            ResourceMineSystem resourceMine,
            InventorySystem inv,
            IList<CombatUnitState> allTroops,
            IDictionary<string, WorldGrid3D> planetGrids)
        {
            var reports = new List<string>();
            if (galaxy == null || galaxy.Planets == null || resourceMine == null || inv == null) return reports;

            foreach (var planet in galaxy.Planets)
            {
                if (planet == null) continue;
                var workers = resourceMine.Workers != null ? resourceMine.GetWorkersOnPlanet(planet.PlanetId) : null;
                int workerCount = workers != null ? workers.Count : 0;
                var garrison = GetOrCreateGarrison(planet.PlanetId);
                var grid = ResolvePlanetGrid(planetGrids, planet.PlanetId);
                int fortificationPower = ComputeFortificationDefensePower(grid, BaseBuildZone.Expanded);
                if (workerCount == 0 && !garrison.OutpostEstablished && fortificationPower <= 0) continue;
                if (string.Equals(planet.PlanetId, MainBasePlanetId, StringComparison.OrdinalIgnoreCase)) continue; // Base principal é defendida diretamente pelo jogador

                // Conta guerreiros vivos destacados + naves de escolta + fortificações colocadas na colônia
                int defendersPower = ComputeGarrisonDefensePower(garrison, allTroops) + fortificationPower;

                int requiredPower = planet.Rarity == PlanetRarity.Legendary ? 4 :
                                    planet.Rarity == PlanetRarity.Rare ? 2 : 1;

                if (defendersPower >= requiredPower)
                {
                    reports.Add(fortificationPower > 0
                        ? Pick7(
                            $"Defense of {planet.Name}: Troops, ships, and fortifications (+{fortificationPower}) successfully repelled local monsters!",
                            $"Defesa de {planet.Name}: Tropas, naves e fortificações (+{fortificationPower}) repeliram os monstros locais com sucesso!",
                            $"Defesa de {planet.Name}: Tropas, naves e fortificações (+{fortificationPower}) repeliram os monstros locais com sucesso!",
                            $"{planet.Name} 防御战：部队、星舰与防御工事（+{fortificationPower}）成功击退了当地怪物！",
                            $"Défense de {planet.Name} : Troupes, vaisseaux et fortifications (+{fortificationPower}) ont repoussé les monstres locaux avec succès !",
                            $"Verteidigung von {planet.Name}: Truppen, Schiffe und Befestigungen (+{fortificationPower}) haben die lokalen Monster erfolgreich abgewehrt!",
                            $"دفاع {planet.Name}: نجحت القوات والسفن والتحصينات (+{fortificationPower}) في صد الوحوش المحلية!")
                        : Pick7(
                            $"Defense of {planet.Name}: Troops and ships successfully repelled local monsters!",
                            $"Defesa de {planet.Name}: Tropas e naves repeliram os monstros locais com sucesso!",
                            $"Defesa de {planet.Name}: Tropas e naves repeliram os monstros locais com sucesso!",
                            $"{planet.Name} 防御战：部队与星舰成功击退了当地怪物！",
                            $"Défense de {planet.Name} : Troupes et vaisseaux ont repoussé les monstres locaux avec succès !",
                            $"Verteidigung von {planet.Name}: Truppen und Schiffe haben die lokalen Monster erfolgreich abgewehrt!",
                            $"دفاع {planet.Name}: نجحت القوات والسفن في صد الوحوش المحلية!"));
                }
                else
                {
                    // Sem escudo: não colocou tropas/fortificações suficientes -> perde recursos e 1 minerador!
                    int lostRes = 2;
                    if (planet.AvailableResources != null && planet.AvailableResources.Count > 0)
                    {
                        foreach (var rt in planet.AvailableResources)
                        {
                            int have = resourceMine.GetResourceAmount(rt);
                            int take = Math.Min(lostRes, have);
                            if (take > 0) resourceMine.ConsumeResource(rt, take, inv);
                        }
                    }

                    if (workerCount > 0 && resourceMine.Workers != null)
                    {
                        var lostWorker = workers[workerCount - 1];
                        if (resourceMine.Workers.Remove(lostWorker))
                        {
                            if (workerCount == 1)
                            {
                                reports.Add(Pick7(
                                    $"CRITICAL ALERT ON {planet.Name}: Not enough troops to defend! Monsters destroyed the LAST miner ({lostWorker.Name}) — extraction halted and resources looted! Send troops and a new miner.",
                                    $"ALERTA CRÍTICO EM {planet.Name}: Sem tropas suficientes para defender! Monstros destruíram o ÚLTIMO minerador ({lostWorker.Name}) — extração paralisada e recursos saqueados! Envie tropas e um novo minerador.",
                                    $"ALERTA CRÍTICO EM {planet.Name}: Sem tropas suficientes para defender! Monstros destruíram o ÚLTIMO mineiro ({lostWorker.Name}) — extração paralisada e recursos saqueados! Envie tropas e um novo mineiro.",
                                    $"{planet.Name} 危急警报：防守兵力不足！怪物摧毁了最后一名矿工（{lostWorker.Name}）— 开采中断且资源被劫掠！请派遣部队与新矿工。",
                                    $"ALERTE CRITIQUE SUR {planet.Name} : Troupes insuffisantes pour défendre ! Les monstres ont détruit le DERNIER mineur ({lostWorker.Name}) — extraction interrompue et ressources pillées ! Envoyez des troupes et un nouveau mineur.",
                                    $"KRITISCHER ALARM AUF {planet.Name}: Nicht genug Truppen zur Verteidigung! Monster haben den LETZTEN Minenarbeiter ({lostWorker.Name}) vernichtet — Förderung gestoppt und Ressourcen geplündert! Sende Truppen und einen neuen Minenarbeiter.",
                                    $"إنذار حرج في {planet.Name}: لا توجد قوات كافية للدفاع! دمرت الوحوش آخر عامل منجم ({lostWorker.Name}) — توقف الاستخراج ونُهبت الموارد! أرسل قوات وعامل منجم جديداً."));
                            }
                            else
                            {
                                reports.Add(Pick7(
                                    $"ATTACK ON {planet.Name}: Not enough troops to defend! Monsters destroyed {lostWorker.Name} ({workerCount - 1} remaining) and looted resources!",
                                    $"ATAQUE EM {planet.Name}: Sem tropas suficientes para defender! Monstros destruíram {lostWorker.Name} (restam {workerCount - 1}) e saquearam recursos!",
                                    $"ATAQUE EM {planet.Name}: Sem tropas suficientes para defender! Monstros destruíram {lostWorker.Name} (restam {workerCount - 1}) e saquearam recursos!",
                                    $"{planet.Name} 遭遇袭击：防守兵力不足！怪物摧毁了 {lostWorker.Name}（剩余 {workerCount - 1} 名）并劫掠了资源！",
                                    $"ATTAQUE SUR {planet.Name} : Troupes insuffisantes pour défendre ! Les monstres ont détruit {lostWorker.Name} ({workerCount - 1} restant(s)) et pillé des ressources !",
                                    $"ANGRIFF AUF {planet.Name}: Nicht genug Truppen zur Verteidigung! Monster haben {lostWorker.Name} vernichtet ({workerCount - 1} übrig) und Ressourcen geplündert!",
                                    $"هجوم على {planet.Name}: لا توجد قوات كافية للدفاع! دمرت الوحوش {lostWorker.Name} (المتبقي {workerCount - 1}) ونهبت الموارد!"));
                            }
                        }
                        else
                        {
                            reports.Add(Pick7(
                                $"ALERT ON {planet.Name}: Not enough troops to defend! Resources were looted by monsters.",
                                $"ALERTA EM {planet.Name}: Sem tropas suficientes para defender! Recursos foram saqueados por monstros.",
                                $"ALERTA EM {planet.Name}: Sem tropas suficientes para defender! Recursos foram saqueados por monstros.",
                                $"{planet.Name} 警报：防守兵力不足！资源遭到怪物劫掠。",
                                $"ALERTE SUR {planet.Name} : Troupes insuffisantes pour défendre ! Des ressources ont été pillées par des monstres.",
                                $"ALARM AUF {planet.Name}: Nicht genug Truppen zur Verteidigung! Ressourcen wurden von Monstern geplündert.",
                                $"إنذار في {planet.Name}: لا توجد قوات كافية للدفاع! نهبت الوحوش الموارد."));
                        }
                    }
                    else
                    {
                        reports.Add(Pick7(
                            $"ATTACK ON {planet.Name}: Outpost without guard warriors was raided by monsters!",
                            $"ATAQUE EM {planet.Name}: Posto sem guerreiros de guarda sofreu saque de monstros!",
                            $"ATAQUE EM {planet.Name}: Posto sem guerreiros de guarda sofreu saque de monstros!",
                            $"{planet.Name} 遭遇袭击：无人驻守的前哨遭到怪物劫掠！",
                            $"ATTAQUE SUR {planet.Name} : L'avant-poste sans guerriers de garde a été pillé par des monstres !",
                            $"ANGRIFF AUF {planet.Name}: Außenposten ohne Wachkrieger wurde von Monstern geplündert!",
                            $"هجوم على {planet.Name}: تعرض المركز غير المحروس لنهب الوحوش!"));
                    }
                }
            }
            return reports;
        }
    }
}
