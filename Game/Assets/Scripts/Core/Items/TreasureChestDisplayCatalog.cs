using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;

namespace PlanetDiscover.Core.Items
{
    public readonly struct ChestSourcePresentation
    {
        public readonly string Title;
        public readonly string SourceTag;
        public readonly bool IsMiniBoss;
        public readonly bool IsBoss;
        public readonly bool IsGeneral;

        public ChestSourcePresentation(string title, string sourceTag, bool isMiniBoss, bool isBoss, bool isGeneral)
        {
            Title = title ?? string.Empty;
            SourceTag = sourceTag ?? string.Empty;
            IsMiniBoss = isMiniBoss;
            IsBoss = isBoss;
            IsGeneral = isGeneral;
        }
    }

    /// <summary>
    /// Pure-Core presentation helpers for Treasure Chest headers, item names,
    /// missing item descriptions, effect lines, fallback icon paths, categories,
    /// and locale-aware numeric formatting.
    /// </summary>
    public static class TreasureChestDisplayCatalog
    {
        private readonly struct LocalizedDesc
        {
            public readonly string Br;
            public readonly string Pt;
            public readonly string En;
            public readonly string Fr;
            public readonly string Al;
            public readonly string Ch;
            public readonly string Ar;

            public LocalizedDesc(string br, string pt, string en, string fr, string al, string ch, string ar)
            {
                Br = br;
                Pt = pt;
                En = en;
                Fr = fr;
                Al = al;
                Ch = ch;
                Ar = ar;
            }

            public string Pick(GameLanguage lang)
            {
                switch (lang)
                {
                    case GameLanguage.PT: return Pt;
                    case GameLanguage.EN: return En;
                    case GameLanguage.FR: return Fr;
                    case GameLanguage.AL: return Al;
                    case GameLanguage.CH: return Ch;
                    case GameLanguage.AR: return Ar;
                    default: return Br;
                }
            }
        }

        private static readonly HashSet<string> UppercasePreservedTokens = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "SOB", "ANU", "AI", "IA", "HP", "MP", "CT", "XP", "JP",
            "II", "III", "IV", "VI", "VII", "VIII", "IX", "X", "XI", "XII",
            "T1", "T2", "T3", "T4", "T5", "T6",
            "3D", "HQ", "VIP", "CPU", "DNA", "EMP", "NPC", "UV"
        };

        private static readonly HashSet<string> LowercaseConnectorWords = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "de", "da", "do", "das", "dos", "e", "em", "na", "no", "nas", "nos",
            "a", "o", "as", "os", "of", "the", "and", "du", "des", "la", "le", "les",
            "von", "der", "die", "und", "im"
        };

        private static readonly HashSet<string> RarityAndMetaTokens = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "normal", "comum", "common",
            "raro", "rara", "rare",
            "epico", "epica", "épico", "épica", "epic",
            "lendario", "lendaria", "lendário", "lendária", "legendary",
            "ultralendario", "ultralendaria", "ultralendário", "ultralendária",
            "ultra lendario", "ultra lendaria", "ultra lendário", "ultra lendária", "ultra legendary",
            "unico", "unica", "único", "única", "unique",
            "unico de chefe", "único de chefe", "boss unique",
            "especial", "special",
            "3d", "2 maos", "2 mãos", "2h", "nave", "tier"
        };

        private static readonly HashSet<string> BareRankNames = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "chefe", "boss", "unique boss", "uniqueboss", "chefe unico", "chefe único",
            "mini-chefe", "mini chefe", "minichefe", "mini-boss", "mini boss", "miniboss",
            "sub-boss", "subboss", "sous-boss",
            "general", "général"
        };

        private static readonly Dictionary<string, LocalizedDesc> CompassTranslations =
            new Dictionary<string, LocalizedDesc>(StringComparer.OrdinalIgnoreCase)
            {
                ["norte"] = new LocalizedDesc("Norte", "Norte", "North", "Nord", "Nord", "北", "الشمال"),
                ["north"] = new LocalizedDesc("Norte", "Norte", "North", "Nord", "Nord", "北", "الشمال"),
                ["sul"] = new LocalizedDesc("Sul", "Sul", "South", "Sud", "Süd", "南", "الجنوب"),
                ["south"] = new LocalizedDesc("Sul", "Sul", "South", "Sud", "Süd", "南", "الجنوب"),
                ["leste"] = new LocalizedDesc("Leste", "Este", "East", "Est", "Ost", "东", "الشرق"),
                ["este"] = new LocalizedDesc("Leste", "Este", "East", "Est", "Ost", "东", "الشرق"),
                ["east"] = new LocalizedDesc("Leste", "Este", "East", "Est", "Ost", "东", "الشرق"),
                ["oeste"] = new LocalizedDesc("Oeste", "Oeste", "West", "Ouest", "West", "西", "الغرب"),
                ["west"] = new LocalizedDesc("Oeste", "Oeste", "West", "Ouest", "West", "西", "الغرب")
            };

        private static readonly Dictionary<string, LocalizedDesc> MissingItemDescriptions =
            new Dictionary<string, LocalizedDesc>(StringComparer.OrdinalIgnoreCase)
            {
                ["seed_turnip"] = new LocalizedDesc(
                    "Plante em solo fértil para cultivar Nabo Estelar.",
                    "Plante em solo fértil para cultivar Nabo Estelar.",
                    "Plant in fertile soil to grow Star Turnip.",
                    "Plantez en sol fertile pour cultiver le Navet Stellaire.",
                    "In fruchtbaren Boden pflanzen, um Sternrübe anzubauen.",
                    "种在肥沃土地上，培育星辰芜菁。",
                    "ازرعها في تربة خصبة لزراعة لفت النجوم."),
                ["crop_turnip"] = new LocalizedDesc(
                    "Colheita temperada fresca, ideal para comércio ou receitas básicas.",
                    "Colheita temperada fresca, ideal para comércio ou receitas básicas.",
                    "Fresh temperate harvest, ideal for trade or basic recipes.",
                    "Récolte tempérée fraîche, idéale pour le commerce ou les recettes de base.",
                    "Frische Ernte aus gemäßigtem Klima, ideal für Handel oder einfache Rezepte.",
                    "新鲜的温带作物，适合交易或基础料理。",
                    "محصول طازج من مناخ معتدل، مثالي للتجارة أو الوصفات الأساسية."),
                ["seed_moonwheat"] = new LocalizedDesc(
                    "Plante para cultivar Trigo Lunar, grão de biomas oceânicos.",
                    "Plante para cultivar Trigo Lunar, cereal de biomas oceânicos.",
                    "Plant to grow Moonwheat, a grain native to oceanic biomes.",
                    "Plantez pour cultiver du Blé Lunaire, céréale des biomes océaniques.",
                    "Pflanzen, um Mondweizen anzubauen, ein Getreide ozeanischer Biome.",
                    "种下可培育月麦，产自海洋生态系。",
                    "ازرعها لتنمو قمح القمر، من حبوب المناطق المحيطية."),
                ["crop_moonwheat"] = new LocalizedDesc(
                    "Grão suave colhido sob brisa oceânica; base para refeições energéticas.",
                    "Cereal suave colhido sob brisa oceânica; base para refeições energéticas.",
                    "Mild grain grown under oceanic breezes; a staple for energizing meals.",
                    "Céréale douce cultivée sous la brise océanique; base de repas énergétiques.",
                    "Mildes Getreide aus ozeanischer Brise; Grundlage für kräftigende Mahlzeiten.",
                    "海风孕育的温润谷物，是高能料理的原料。",
                    "حبوب خفيفة تُزرع تحت نسيم المحيط؛ أساس لوجبات الطاقة."),
                ["seed_solarpepper"] = new LocalizedDesc(
                    "Plante para cultivar Pimenta Solar, especiaria de clima vulcânico.",
                    "Plante para cultivar Pimenta Solar, especiaria de clima vulcânico.",
                    "Plant to grow Solar Pepper, a spice thriving in volcanic heat.",
                    "Plantez pour cultiver du Piment Solaire, épice des climats volcaniques.",
                    "Pflanzen, um Sonnenpfeffer anzubauen, ein Gewürz vulkanischer Hitze.",
                    "种下可培育太阳辣椒，喜火山炎热气候。",
                    "ازرعها لزراعة فلفل الشمس، توابل تنمو في المناخ البركاني."),
                ["crop_solarpepper"] = new LocalizedDesc(
                    "Especiaria ardente de biomas vulcânicos; valoriza pratos de combate.",
                    "Especiaria ardente de biomas vulcânicos; valoriza pratos de combate.",
                    "Fiery spice from volcanic biomes; boosts the value of combat dishes.",
                    "Épice ardente des biomes volcaniques; rehausse les plats de combat.",
                    "Feuriges Gewürz aus Vulkanbiomen; wertet Kampfgerichte auf.",
                    "火山生态出产的辛辣作物，适合制作战斗料理。",
                    "توابل حارة من المناطق البركانية؛ تعزز أطباق القتال."),
                ["seed_crystalberry"] = new LocalizedDesc(
                    "Semente rara para cultivar Fruta-Cristal em solo cristalino.",
                    "Semente rara para cultivar Fruta-Cristal em solo cristalino.",
                    "Rare seed used to cultivate Crystalberry in crystalline soil.",
                    "Graine rare pour cultiver la Baie de Cristal en sol cristallin.",
                    "Seltener Samen für Kristallbeeren auf kristallinem Boden.",
                    "稀有种子，可在水晶土壤中培育水晶果。",
                    "بذور نادرة لزراعة ثمرة الكريستال في تربة بلورية."),
                ["crop_crystalberry"] = new LocalizedDesc(
                    "Fruta luminosa de alto valor, colhida em biomas cristalinos.",
                    "Fruta luminosa de elevado valor, colhida em biomas cristalinos.",
                    "Luminous high-value fruit harvested from crystalline biomes.",
                    "Fruit lumineux de grande valeur, récolté dans les biomes cristallins.",
                    "Leuchtende, wertvolle Frucht aus kristallinen Biomen.",
                    "产自水晶生态的高价值发光果实。",
                    "فاكهة مضيئة عالية القيمة تُحصد من المناطق البلورية."),
                ["prod_milk"] = new LocalizedDesc(
                    "Leite fresco da fazenda espacial, nutritivo e ótimo para culinária.",
                    "Leite fresco da quinta espacial, nutritivo e ótimo para culinária.",
                    "Fresh space-farm milk, nutritious and ideal for cooking.",
                    "Lait frais de ferme spatiale, nutritif et idéal en cuisine.",
                    "Frische Weltraumfarm-Milch, nahrhaft und ideal zum Kochen.",
                    "新鲜的太空农场牛奶，营养丰富，适合烹饪。",
                    "حليب طازج من مزرعة الفضاء، مغذٍ ومثالي للطهي."),
                ["prod_egg"] = new LocalizedDesc(
                    "Ovo raro de casca translúcida; ingrediente valioso de receitas e comércio.",
                    "Ovo raro de casca translúcida; ingrediente valioso de receitas e comércio.",
                    "Rare egg with a translucent shell; prized for recipes and trade.",
                    "Œuf rare à coquille translucide; prisé pour les recettes et le commerce.",
                    "Seltenes Ei mit durchscheinender Schale; begehrt für Rezepte und Handel.",
                    "外壳晶莹的稀有蛋类，可用于料理与高价交易。",
                    "بيضة نادرة بقشرة شفافة؛ قيّمة للوصفات والتجارة."),
                ["prod_wool"] = new LocalizedDesc(
                    "Fibra leve e resistente obtida de animais de biomas áridos.",
                    "Fibra leve e resistente obtida de animais de biomas áridos.",
                    "Light, resilient fiber gathered from animals in arid biomes.",
                    "Fibre légère et résistante issue d'animaux des biomes arides.",
                    "Leichte, robuste Faser von Tieren aus ariden Biomen.",
                    "取自干旱生态动物的轻韧生物毛纤维。",
                    "ألياف خفيفة ومتينة تُجمع من حيوانات المناطق الجافة."),
                ["ore_iron"] = new LocalizedDesc(
                    "Minério metálico essencial para forja, reparos e melhorias básicas.",
                    "Minério metálico essencial para forja, reparações e melhorias básicas.",
                    "Essential metallic ore for forging, repairs, and basic upgrades.",
                    "Minerai métallique essentiel pour la forge, les réparations et les améliorations.",
                    "Wichtiges Metallerz für Schmiede, Reparaturen und Grundverbesserungen.",
                    "用于锻造、维修与基础强化的常用金属矿石。",
                    "خام معدني أساسي للحدادة والإصلاحات والترقيات الأساسية."),
                ["ore_crystal"] = new LocalizedDesc(
                    "Cristal energético refinado em biomas cristalinos para tecnologia e magia.",
                    "Cristal energético refinado em biomas cristalinos para tecnologia e magia.",
                    "Energetic crystal from crystalline biomes used in tech and arcane craft.",
                    "Cristal énergétique des biomes cristallins utilisé en technologie et magie.",
                    "Energiereicher Kristall aus Kristallbiomen für Technik und Magie.",
                    "产自水晶生态的能量晶体，用于科技与奥术制造。",
                    "بلورة طاقة من المناطق البلورية تُستخدم في التقنية والسحر."),
                ["ore_meteor"] = new LocalizedDesc(
                    "Liga celeste de alto impacto, forjada no calor de planetas vulcânicos.",
                    "Liga celeste de alto impacto, forjada no calor de planetas vulcânicos.",
                    "High-grade celestial alloy forged in the heat of volcanic worlds.",
                    "Alliage céleste de haute densité forgé sur les mondes volcaniques.",
                    "Hochwertige Himmelslegierung aus der Hitze vulkanischer Welten.",
                    "源自火山星球的高强度天体陨铁碎片。",
                    "سبيكة سماوية عالية الجودة تشكلت في حرارة الكواكب البركانية."),
                ["res_metals"] = new LocalizedDesc(
                    "Recurso mineral extraído na mineração planetária; usado em forja e nave.",
                    "Recurso mineral extraído na mineração planetária; usado em forja e nave.",
                    "Planetary mining resource used in crafting, forging, and ship upgrades.",
                    "Ressource minière planétaire utilisée pour la forge et le vaisseau.",
                    "Planetares Bergbau-Metall für Herstellung, Schmiede und Schiffsausbau.",
                    "行星开采获得的金属资源，用于锻造与飞船升级。",
                    "مورد معدني من التعدين الكوكبي يُستخدم في التصنيع وترقية السفينة."),
                ["res_organic"] = new LocalizedDesc(
                    "Composto biológico exclusivo para criação e sustento de tropas vivas.",
                    "Composto biológico exclusivo para criação e sustento de tropas vivas.",
                    "Biological compound exclusive for creating and sustaining living troops.",
                    "Composé biologique exclusif pour créer et entretenir les troupes vivantes.",
                    "Biologische Verbindung ausschließlich zur Erschaffung und Versorgung lebender Truppen.",
                    "专用于创建与供养活体部队的生物有机质。",
                    "مركب بيولوجي مخصص حصريًا لإنشاء وإعالة القوات الحية."),
                ["res_minerals"] = new LocalizedDesc(
                    "Minerais puros extraídos do subsolo; essenciais para módulos e ligas.",
                    "Minerais puros extraídos do subsolo; essenciais para módulos e ligas.",
                    "Pure subterranean minerals essential for ship modules and alloys.",
                    "Minéraux purs extraits du sous-sol; essentiels aux modules et alliages.",
                    "Reine Untergrundminerale, wichtig für Module und Legierungen.",
                    "开采自地层的纯净矿物，用于模块与合金制造。",
                    "معادن نقية مستخرجة من باطن الأرض؛ ضرورية للوحدات والسبائك."),
                ["drop_slime"] = new LocalizedDesc(
                    "Substância viscosa obtida de monstros; útil em síntese e comércio.",
                    "Substância viscosa obtida de monstros; útil em síntese e comércio.",
                    "Viscous monster residue useful for synthesis and trade.",
                    "Substance visqueuse issue de monstres; utile en synthèse et commerce.",
                    "Zähflüssiger Monsterrückstand, nützlich für Synthese und Handel.",
                    "击败怪物掉落的生物凝胶，可用于合成或交易。",
                    "مادة لزجة تسقط من الوحوش؛ مفيدة في التركيب والتجارة."),
                ["drop_magma"] = new LocalizedDesc(
                    "Núcleo térmico de criaturas vulcânicas; excelente fonte de energia bruta.",
                    "Núcleo térmico de criaturas vulcânicas; excelente fonte de energia bruta.",
                    "Thermal core from volcanic creatures; a potent raw energy source.",
                    "Noyau thermique de créatures volcaniques; puissante source d'énergie.",
                    "Thermischer Kern vulkanischer Wesen; starke rohe Energiequelle.",
                    "火山生物掉落的炽热核心，蕴含强劲热能。",
                    "نواة حرارية من مخلوقات بركانية؛ مصدر قوي للطاقة الخام."),
                ["drop_void"] = new LocalizedDesc(
                    "Resíduo raro de entidades abissais; valioso para criações avançadas.",
                    "Resíduo raro de entidades abissais; valioso para criações avançadas.",
                    "Rare residue from abyssal entities; prized for advanced crafting.",
                    "Résidu rare d'entités abyssales; précieux pour l'artisanat avancé.",
                    "Seltener Rückstand abyssaler Wesen; wertvoll für gehobene Herstellung.",
                    "深渊生物掉落的稀有虚空精华，适合高阶制造。",
                    "بقايا نادرة من كائنات الهاوية؛ ثمينة للتصنيع المتقدم."),
                ["item_fertilizer"] = new LocalizedDesc(
                    "Enriquece o solo da plantação e acelera o crescimento das colheitas.",
                    "Enriquece o solo da plantação e acelera o crescimento das colheitas.",
                    "Enriches farm soil and accelerates crop growth.",
                    "Enrichit le sol agricole et accélère la croissance des cultures.",
                    "Reichert den Ackerboden an und beschleunigt das Pflanzenwachstum.",
                    "肥沃农田土壤，加快作物生长速度。",
                    "يثري تربة المزرعة ويسرع نمو المحاصيل."),
                ["item_medkit"] = new LocalizedDesc(
                    "Restaura a vitalidade e o bem-estar dos animais da fazenda espacial.",
                    "Restaura a vitalidade e o bem-estar dos animais da quinta espacial.",
                    "Restores vitality and health to your space-farm animals.",
                    "Restaure la vitalité et la santé des animaux de la ferme spatiale.",
                    "Stellt Vitalität und Gesundheit der Weltraumfarm-Tiere wieder her.",
                    "恢复太空农场动物的活力与健康状态。",
                    "يعيد الحيوية والصحة لحيوانات مزرعة الفضاء."),
                ["item_animal_feed"] = new LocalizedDesc(
                    "Alimento balanceado para nutrir os animais e manter a produção ativa.",
                    "Alimento equilibrado para nutrir os animais e manter a produção ativa.",
                    "Balanced feed to nourish farm animals and keep production steady.",
                    "Fourrage équilibré pour nourrir les animaux et maintenir la production.",
                    "Ausgewogenes Futter zur Versorgung der Tiere und stabilen Produktion.",
                    "营养均衡的太空饲料，维持农场动物稳定产出。",
                    "علف متوازن لتغذية الحيوانات والحفاظ على استمرارية الإنتاج."),
                ["item_warp_fuel"] = new LocalizedDesc(
                    "Combustível estelar usado para alimentar viagens de dobra da nave.",
                    "Combustível estelar usado para alimentar viagens de dobra da nave.",
                    "Stellar fuel cell used to power your ship's warp jumps.",
                    "Cellule stellaire alimentant les sauts de distorsion du vaisseau.",
                    "Sternenbrennstoffzelle für die Warpsprünge deines Schiffs.",
                    "为飞船曲率跃迁供能的星际燃料电池。",
                    "خلية وقود نجمية لتشغيل قفزات الالتواء لسفينتك.")
            };

        private static readonly LocalizedDesc DefaultUnknownDescription = new LocalizedDesc(
            "Relíquia recuperada durante a exploração.",
            "Relíquia recuperada durante a exploração.",
            "Relic recovered during exploration.",
            "Relique récupérée lors de l'exploration.",
            "Während der Erkundung geborgenes Relikt.",
            "探索中回收的遗物。",
            "أثر تم العثور عليه أثناء الاستكشاف.");

        private static readonly LocalizedDesc CommonChestTitle = new LocalizedDesc(
            "Baú do Tesouro", "Baú do Tesouro", "Treasure Chest", "Coffre au Trésor", "Schatztruhe", "宝箱", "صندوق الكنز");

        private static readonly LocalizedDesc SuperChestTitle = new LocalizedDesc(
            "Super Baú do Tesouro", "Super Baú do Tesouro", "Super Treasure Chest", "Super Coffre au Trésor", "Super-Schatztruhe", "超级宝箱", "صندوق الكنز الفائق");

        private static readonly LocalizedDesc SuperChestPrefix = new LocalizedDesc(
            "Super Baú", "Super Baú", "Super Chest", "Super Coffre", "Super-Truhe", "超级宝箱", "الصندوق الفائق");

        private static readonly LocalizedDesc AncestralChestTitle = new LocalizedDesc(
            "Baú Ancestral", "Baú Ancestral", "Ancestral Chest", "Coffre Ancestral", "Ahnentruhe", "远古宝箱", "صندوق الأجداد");

        private static readonly LocalizedDesc MiniBossTag = new LocalizedDesc(
            "Recompensa de Mini-Chefe", "Recompensa de Mini-Chefe", "Mini-Boss Reward", "Récompense de Mini-Boss", "Mini-Boss-Belohnung", "小头目奖励", "مكافأة الزعيم المصغر");

        private static readonly LocalizedDesc BossTag = new LocalizedDesc(
            "Recompensa de Chefe", "Recompensa de Chefe", "Boss Reward", "Récompense de Boss", "Boss-Belohnung", "首领奖励", "مكافأة الزعيم");

        private static readonly LocalizedDesc GeneralTag = new LocalizedDesc(
            "Recompensa de General", "Recompensa de General", "General Reward", "Récompense de Général", "General-Belohnung", "将军奖励", "مكافأة الجنرال");

        private static readonly Regex RankTagRegex = new Regex(
            @"[\(\[]\s*(?:mini[\s\-]*chefe|mini[\s\-]*boss|sub[\s\-]*chefe|sub[\s\-]*boss|sous[\s\-]*boss|chefe(?:\s+(?:único|unico))?|unique[\s\-]*boss|boss(?:\s+unique)?|general|général)\s*[\)\]]",
            RegexOptions.IgnoreCase | RegexOptions.Compiled);

        private static readonly Regex MiniBossWordRegex = new Regex(
            @"(?:mini[\s\-]*chefe|mini[\s\-]*boss|sub[\s\-]*chefe|sub[\s\-]*boss|sous[\s\-]*boss)",
            RegexOptions.IgnoreCase | RegexOptions.Compiled);

        private static readonly Regex BossWordRegex = new Regex(
            @"\b(?:chefe|boss|unique[\s\-]*boss)\b",
            RegexOptions.IgnoreCase | RegexOptions.Compiled);

        private static readonly Regex GeneralWordRegex = new Regex(
            @"\b(?:general|général)\b",
            RegexOptions.IgnoreCase | RegexOptions.Compiled);

        private static readonly Regex TrailingBracketRegex = new Regex(
            @"\s*\[([^\]]+)\]\s*$",
            RegexOptions.Compiled);

        private static readonly Regex TrailingParenTierRarityRegex = new Regex(
            @"\s*\(([^)]+)\)\s*$",
            RegexOptions.Compiled);

        private static readonly Regex TrailingTierParenRegex = new Regex(
            @"(?:\s*[\-—–·])?\s*\bT[1-6]\s*\(([^)]+)\)\s*$",
            RegexOptions.IgnoreCase | RegexOptions.Compiled);

        private static readonly Regex TrailingEnhancementRegex = new Regex(
            @"\s+(\+\d+)\s*$",
            RegexOptions.Compiled);

        private static readonly Regex LeadingDescTagRegex = new Regex(
            @"^\s*\[([^\]]+)\]\s*",
            RegexOptions.Compiled);

        private static readonly Regex SkillBoostDescRegex = new Regex(
            @"(?:\b(?:concede|grants|octroie|gew[aä]hrt)\s+)?([+\-]?\d+(?:[.,]\d+)?%)\s*(?:de\s+)?(?:exclusiv(?:a|o|e)\s+)?(?:pot[eê]ncia|power|puissance|st[aä]rke)(?:\s+exclusiv(?:a|o|e))?\s+(?:em|na\s+habilidade|on\s+skill|sur\s+la\s+comp[eé]tence|f[uü]r\s+die\s+f[aä]higkeit)\s*(?:\[([^\]]+)\]|([^\[\].,;]+?)(?=\s+(?:e|and|et|und)\s+[+\-]?\d|\s*[.,;]|$))([^\.]*)",
            RegexOptions.IgnoreCase | RegexOptions.Compiled);

        private static readonly Regex SkillBoostEffectRegex = new Regex(
            @"^([+\-]?\d+(?:[.,]\d+)?%)\s*(?:de\s+)?(?:exclusiv(?:a|o|e)\s+)?(?:pot[eê]ncia|power|puissance|st[aä]rke)(?:\s+exclusiv(?:a|o|e))?\s+(?:em|na\s+habilidade|on\s+skill|sur\s+la\s+comp[eé]tence|f[uü]r\s+die\s+f[aä]higkeit)\s*(?:\[([^\]]+)\]|([^\[\]]+?)(?=\s+(?:e|and|et|und)\s+[+\-]?\d|$))(.*)$",
            RegexOptions.IgnoreCase | RegexOptions.Compiled);

        private static readonly Regex SkillMpCostTailRegex = new Regex(
            @"^(?:e|and|et|und)\s+([+\-]?\d+(?:[.,]\d+)?%)\s*(?:de\s+)?custo\s+de\s+MP\s+da\s+habilidade$",
            RegexOptions.IgnoreCase | RegexOptions.Compiled);

        private static readonly Regex ExclusiveWordRegex = new Regex(
            @"\bexclusiv(?:a|o|e|as|os|es)?\b",
            RegexOptions.IgnoreCase | RegexOptions.Compiled);

        private static readonly Regex MultiSpaceRegex = new Regex(@"\s{2,}", RegexOptions.Compiled);

        private static readonly Regex MultiDotRegex = new Regex(@"\.{2,}", RegexOptions.Compiled);

        private static readonly Regex RawTierTokenRegex = new Regex(@"^T[1-6]$", RegexOptions.IgnoreCase | RegexOptions.Compiled);

        private static readonly Regex RawTierNumberRegex = new Regex(@"_t([1-6])(?:\b|$)", RegexOptions.IgnoreCase | RegexOptions.Compiled);

        private static readonly Regex CloneSuffixRegex = new Regex(@"\s*\(clone\)\s*$", RegexOptions.IgnoreCase | RegexOptions.Compiled);

        private static readonly NumberFormatInfo CommaDecimalFormat = CreateNumberFormat(",", ".");
        private static readonly NumberFormatInfo DotDecimalFormat = CreateNumberFormat(".", ",");

        private static NumberFormatInfo CreateNumberFormat(string decimalSep, string groupSep)
        {
            var nfi = (NumberFormatInfo)CultureInfo.InvariantCulture.NumberFormat.Clone();
            nfi.NumberDecimalSeparator = decimalSep;
            nfi.NumberGroupSeparator = groupSep;
            return nfi;
        }

        private static bool UsesCommaDecimal(GameLanguage lang)
        {
            return lang == GameLanguage.BR
                || lang == GameLanguage.PT
                || lang == GameLanguage.FR
                || lang == GameLanguage.AL;
        }

        private static NumberFormatInfo GetNumberFormat(GameLanguage lang)
        {
            return UsesCommaDecimal(lang) ? CommaDecimalFormat : DotDecimalFormat;
        }

        public static ChestSourcePresentation FormatChestHeader(TreasureChestOpenResult result, GameLanguage lang = GameLanguage.BR)
        {
            if (result == null)
                return new ChestSourcePresentation(CommonChestTitle.Pick(lang), string.Empty, false, false, false);

            string rawDisplay = result.ChestDisplayName ?? string.Empty;
            string rawSource = result.SourceEnemyName ?? string.Empty;
            string combined = rawDisplay + " " + rawSource;

            bool isMiniBoss = MiniBossWordRegex.IsMatch(combined);
            bool isBoss = !isMiniBoss && BossWordRegex.IsMatch(combined);
            bool isGeneral = !isMiniBoss && !isBoss && GeneralWordRegex.IsMatch(combined);

            bool isSuper = result.IsSuperChest
                || rawDisplay.IndexOf("super baú", StringComparison.OrdinalIgnoreCase) >= 0
                || rawDisplay.IndexOf("super bau", StringComparison.OrdinalIgnoreCase) >= 0
                || rawDisplay.IndexOf("super chest", StringComparison.OrdinalIgnoreCase) >= 0
                || rawDisplay.IndexOf("super_chest", StringComparison.OrdinalIgnoreCase) >= 0
                || rawDisplay.IndexOf("super coffre", StringComparison.OrdinalIgnoreCase) >= 0
                || rawDisplay.IndexOf("super-truhe", StringComparison.OrdinalIgnoreCase) >= 0
                || rawDisplay.IndexOf("超级宝箱", StringComparison.Ordinal) >= 0
                || rawDisplay.IndexOf("صندوق فائق", StringComparison.Ordinal) >= 0;

            string sourceTag = string.Empty;
            if (isMiniBoss) sourceTag = MiniBossTag.Pick(lang);
            else if (isBoss) sourceTag = BossTag.Pick(lang);
            else if (isGeneral) sourceTag = GeneralTag.Pick(lang);

            string cleanedDisplay = TrimTrailingSeparators(StripRankTagsAndCleanup(rawDisplay));
            string cleanedSource = TrimTrailingSeparators(StripRankTagsAndCleanup(rawSource));

            string outerPrefix = cleanedDisplay;
            string embeddedDetail = string.Empty;

            if (!IsRawUnityChestName(rawDisplay))
            {
                int dashIdx = FindDashSeparatorIndex(cleanedDisplay, out int sepLen);
                if (dashIdx > 0)
                {
                    outerPrefix = TrimTrailingSeparators(cleanedDisplay.Substring(0, dashIdx));
                    embeddedDetail = cleanedDisplay.Substring(dashIdx + sepLen).Trim();
                }
                else
                {
                    int openIdx = cleanedDisplay.IndexOf('(');
                    int closeIdx = cleanedDisplay.LastIndexOf(')');
                    if (openIdx >= 0 && closeIdx > openIdx)
                    {
                        outerPrefix = TrimTrailingSeparators(cleanedDisplay.Substring(0, openIdx));
                        embeddedDetail = cleanedDisplay.Substring(openIdx + 1, closeIdx - openIdx - 1).Trim();
                    }
                    else
                    {
                        outerPrefix = TrimTrailingSeparators(cleanedDisplay);
                    }
                }
            }

            // Strip only known rank tags and outer wrapping parens from detail and source strings
            embeddedDetail = TrimTrailingSeparators(UnwrapBalancedParentheses(StripRankTagsAndCleanup(embeddedDetail)));
            cleanedSource = TrimTrailingSeparators(UnwrapBalancedParentheses(cleanedSource));

            string compassLabel = string.Empty;
            if (!string.IsNullOrEmpty(embeddedDetail) && CompassTranslations.TryGetValue(embeddedDetail, out var compass))
            {
                compassLabel = compass.Pick(lang);
                embeddedDetail = string.Empty;
            }

            string enemyName = string.Empty;
            if (!string.IsNullOrEmpty(cleanedSource) && !IsBareRankName(cleanedSource))
                enemyName = cleanedSource;
            else if (!string.IsNullOrEmpty(embeddedDetail) && !IsBareRankName(embeddedDetail))
                enemyName = embeddedDetail;

            enemyName = ToCleanTitleCaseIfAllCaps(TrimTrailingSeparators(CleanEnemyDisplayName(enemyName)));

            string title;
            if (isSuper)
            {
                title = string.IsNullOrEmpty(enemyName)
                    ? SuperChestTitle.Pick(lang)
                    : SuperChestPrefix.Pick(lang) + " — " + enemyName;
            }
            else if (IsRawUnityChestName(rawDisplay))
            {
                string staticTitle = FormatStaticChestTitle(rawDisplay, lang);
                title = string.IsNullOrEmpty(enemyName)
                    ? staticTitle
                    : staticTitle + " — " + enemyName;
            }
            else
            {
                string cleanPrefix = TrimTrailingSeparators(CleanEnemyDisplayName(outerPrefix));
                bool isGenericPrefix = string.IsNullOrEmpty(cleanPrefix)
                    || string.Equals(cleanPrefix, "baú do tesouro", StringComparison.OrdinalIgnoreCase)
                    || string.Equals(cleanPrefix, "bau do tesouro", StringComparison.OrdinalIgnoreCase)
                    || string.Equals(cleanPrefix, "treasure chest", StringComparison.OrdinalIgnoreCase)
                    || string.Equals(cleanPrefix, "baú", StringComparison.OrdinalIgnoreCase)
                    || string.Equals(cleanPrefix, "bau", StringComparison.OrdinalIgnoreCase);

                string baseTitle = isGenericPrefix
                    ? CommonChestTitle.Pick(lang)
                    : ToCleanTitleCaseIfAllCaps(cleanPrefix);

                if (!string.IsNullOrEmpty(enemyName))
                    title = baseTitle + " — " + enemyName;
                else if (!string.IsNullOrEmpty(compassLabel))
                    title = baseTitle + " — " + compassLabel;
                else
                    title = baseTitle;
            }

            return new ChestSourcePresentation(title, sourceTag, isMiniBoss, isBoss, isGeneral);
        }

        public static string FormatStaticChestTitle(string rawObjectName, GameLanguage lang = GameLanguage.BR)
        {
            if (string.IsNullOrWhiteSpace(rawObjectName))
                return CommonChestTitle.Pick(lang);

            string s = CloneSuffixRegex.Replace(rawObjectName.Trim(), string.Empty).Trim();
            if (string.IsNullOrEmpty(s))
                return CommonChestTitle.Pick(lang);

            string low = s.ToLowerInvariant();
            if (low.Contains("super_chest"))
                return SuperChestTitle.Pick(lang);

            if (low.StartsWith("socket_chest_c_", StringComparison.Ordinal))
                return AncestralChestTitle.Pick(lang);

            if (IsRawUnityChestName(s))
                return CommonChestTitle.Pick(lang);

            return ToCleanTitleCaseIfAllCaps(CleanWhitespace(s));
        }

        public static string CleanItemDisplayName(string rawName, ItemDefinition def = null)
        {
            string source = !string.IsNullOrWhiteSpace(rawName)
                ? rawName
                : (def != null && !string.IsNullOrWhiteSpace(def.Name) ? def.Name : (def != null ? def.Id : string.Empty));

            if (string.IsNullOrWhiteSpace(source))
                return string.Empty;

            string s = CleanWhitespace(source);
            string preservedEnhancement = string.Empty;

            // Preserve trailing weapon enhancement (+1..+99) even if followed by metadata tags
            var enhMatch = TrailingEnhancementRegex.Match(s);
            if (enhMatch.Success)
            {
                preservedEnhancement = enhMatch.Groups[1].Value;
                s = s.Substring(0, enhMatch.Index).TrimEnd();
            }

            bool changed = true;
            int guard = 0;
            while (changed && guard < 8)
            {
                changed = false;
                guard++;

                var bracketMatch = TrailingBracketRegex.Match(s);
                if (bracketMatch.Success && IsMetadataTagContent(bracketMatch.Groups[1].Value))
                {
                    s = s.Substring(0, bracketMatch.Index).TrimEnd();
                    changed = true;
                    continue;
                }

                var tierParenMatch = TrailingTierParenRegex.Match(s);
                if (tierParenMatch.Success && IsMetadataTagContent(tierParenMatch.Groups[1].Value))
                {
                    s = s.Substring(0, tierParenMatch.Index).TrimEnd();
                    changed = true;
                    continue;
                }

                var parenMatch = TrailingParenTierRarityRegex.Match(s);
                if (parenMatch.Success && IsParenTierOrRarityTag(parenMatch.Groups[1].Value))
                {
                    s = s.Substring(0, parenMatch.Index).TrimEnd();
                    changed = true;
                    continue;
                }
            }

            // If enhancement sat before the stripped tags, keep it right at the end
            if (string.IsNullOrEmpty(preservedEnhancement))
            {
                s = TrimTrailingSeparators(s);
                return CleanWhitespace(s);
            }

            s = TrimTrailingSeparators(s);
            return CleanWhitespace(s + " " + preservedEnhancement);
        }

        public static string ResolveItemDescription(string itemId, ItemDefinition def, GameLanguage lang = GameLanguage.BR)
        {
            string lookupId = !string.IsNullOrWhiteSpace(itemId) ? itemId : (def != null ? def.Id : string.Empty);

            if (def != null && !string.IsNullOrWhiteSpace(def.Description))
                return CleanItemDescriptionText(def.Description, def, lang);

            if (!string.IsNullOrWhiteSpace(lookupId) && MissingItemDescriptions.TryGetValue(lookupId.Trim(), out var desc))
                return desc.Pick(lang);

            return DefaultUnknownDescription.Pick(lang);
        }

        public static string CleanEffectLine(string rawSpecialEffect, ItemDefinition def, GameLanguage lang = GameLanguage.BR)
        {
            string source = !string.IsNullOrWhiteSpace(rawSpecialEffect)
                ? rawSpecialEffect
                : (def != null ? def.SpecialEffect : string.Empty);

            if (string.IsNullOrWhiteSpace(source))
                return string.Empty;

            string cleaned = CleanWhitespace(source);
            var skillMatch = SkillBoostEffectRegex.Match(cleaned);
            if (skillMatch.Success)
            {
                string pct = skillMatch.Groups[1].Value;
                string skillName = CleanWhitespace(skillMatch.Groups[2].Success
                    ? skillMatch.Groups[2].Value
                    : skillMatch.Groups[3].Value);
                string tail = CleanWhitespace(skillMatch.Groups[4].Value).TrimEnd('.');
                cleaned = FormatSkillBoostPhrase(pct, skillName, tail, lang);
            }
            else
            {
                cleaned = cleaned.Replace("[", string.Empty).Replace("]", string.Empty);
                cleaned = MultiSpaceRegex.Replace(cleaned, " ");
                cleaned = MultiDotRegex.Replace(cleaned, ".");
                cleaned = cleaned.Replace(" .", ".").Replace(" ,", ",");
                cleaned = cleaned.Trim().TrimEnd('.');
            }

            cleaned = CleanWhitespace(cleaned);
            if (string.IsNullOrEmpty(cleaned))
                return string.Empty;

            if (def != null && !string.IsNullOrWhiteSpace(def.Description))
            {
                string cleanDesc = ResolveItemDescription(def.Id, def, lang);
                string normDesc = NormalizeForComparison(cleanDesc);
                string normEff = NormalizeForComparison(cleaned);
                if (!string.IsNullOrEmpty(normEff) && normDesc.Contains(normEff))
                    return string.Empty;
            }

            return cleaned;
        }

        public static string ResolveIconFallbackResourcePath(ItemDefinition def)
        {
            if (def == null)
                return "Textures/UI/Items/relic_dimensional_ring";

            string id = (def.Id ?? string.Empty).Trim().ToLowerInvariant();
            int tier = ResolveTierClamped(def, id);

            if (id.StartsWith("neck_", StringComparison.Ordinal)
                || (def.EquipSlot == EquipmentSlot.Necklace && !string.IsNullOrEmpty(def.BoostedSkillId)))
            {
                return "Textures/UI/Items/neck_skill_t" + tier;
            }

            if (id.StartsWith("col_t6_", StringComparison.Ordinal))
                return "Textures/UI/Items/col_t6_medalhao_borboleta_anu";

            if (GemSocketManager.IsGem(def) || DestinyCrystalGems.IsDestinyCrystal(def.Id))
                return "Textures/UI/Items/gem_opala_t" + tier;

            switch (def.EquipSlot)
            {
                case EquipmentSlot.Weapon:
                case EquipmentSlot.HiddenWeapon:
                    return "Textures/UI/Items/eq_sword_iron";
                case EquipmentSlot.Armor:
                case EquipmentSlot.Forearm:
                case EquipmentSlot.Arm:
                    return "Textures/UI/Items/eq_exoarmor";
                case EquipmentSlot.Headpiece:
                    return "Textures/UI/Items/eq_head_cocar_tech";
                case EquipmentSlot.Feet:
                    return "Textures/UI/Items/eq_feet_boots";
                case EquipmentSlot.Gloves:
                    return "Textures/UI/Items/luv_t1_luvas_taticas";
                case EquipmentSlot.LegShinKnee:
                    return "Textures/UI/Items/cal_t1_calcas_colono";
                case EquipmentSlot.Shield:
                    return "Textures/UI/Items/eq_shield_aegis";
                case EquipmentSlot.Ring:
                case EquipmentSlot.Ring2:
                    return "Textures/UI/Items/eq_ring_aether";
                case EquipmentSlot.Necklace:
                    return tier >= 6
                        ? "Textures/UI/Items/col_t6_medalhao_borboleta_anu"
                        : "Textures/UI/Items/neck_skill_t" + tier;
                case EquipmentSlot.Pet:
                    return "Textures/UI/Items/pet_roundrover";
                case EquipmentSlot.Backpack:
                    return "Textures/UI/Items/eq_backpack_t1";
                case EquipmentSlot.ShipWeapon:
                    return "Textures/UI/Items/ship_wpn_twin_laser";
                case EquipmentSlot.ShipArmor:
                    return "Textures/UI/Items/ship_arm_titanium_plate";
                case EquipmentSlot.ShipModule:
                case EquipmentSlot.ShipRegenAi:
                    return "Textures/UI/Items/ship_mod_ion_thruster";
                case EquipmentSlot.Accessory:
                    return "Textures/UI/Items/relic_dimensional_ring";
            }

            switch (def.Category)
            {
                case ItemCategory.Seed:
                    return "Textures/UI/Items/seed_turnip";
                case ItemCategory.Crop:
                    return "Textures/UI/Items/crop_turnip";
                case ItemCategory.AnimalProduct:
                    return "Textures/UI/Items/prod_milk";
                case ItemCategory.Ore:
                    if (id == "res_metals") return "Textures/UI/Items/res_metals";
                    if (id == "res_organic") return "Textures/UI/Items/res_organic";
                    if (id == "res_minerals") return "Textures/UI/Items/res_minerals";
                    if (id.StartsWith("relic_", StringComparison.Ordinal)) return "Textures/UI/Items/relic_cristal_genese_viva";
                    return "Textures/UI/Items/ore_iron";
                case ItemCategory.MonsterDrop:
                    if (id.Contains("magma") || id.Contains("ign") || id.Contains("fire")) return "Textures/UI/Items/drop_magma";
                    if (id.Contains("void") || id.Contains("vazio") || id.Contains("abiss")) return "Textures/UI/Items/drop_void";
                    return "Textures/UI/Items/drop_slime";
                case ItemCategory.Food:
                    return def.IsDrink
                        ? "Textures/UI/Items/drink_purified_water"
                        : "Textures/UI/Items/food_travel_ration";
                case ItemCategory.Consumable:
                    if (id == "item_fertilizer") return "Textures/UI/Items/item_fertilizer";
                    if (id == "item_animal_feed") return "Textures/UI/Items/item_animal_feed";
                    if (id == "item_warp_fuel") return "Textures/UI/Items/item_warp_fuel";
                    if (id == "item_medkit") return "Textures/UI/Items/item_medkit";
                    return "Textures/UI/Items/pot_heal";
                case ItemCategory.ShipPart:
                    return "Textures/UI/Items/ship_mod_ion_thruster";
                default:
                    return "Textures/UI/Items/relic_dimensional_ring";
            }
        }

        public static string FormatCategoryKey(ItemDefinition def)
        {
            if (def == null) return "generic";

            string id = (def.Id ?? string.Empty).Trim().ToLowerInvariant();
            if (GemSocketManager.IsGem(def) || DestinyCrystalGems.IsDestinyCrystal(def.Id))
                return "gem";

            if (def.IsStoryBound
                || id.StartsWith("relic_", StringComparison.Ordinal)
                || id.StartsWith("frag_", StringComparison.Ordinal)
                || id.StartsWith("crystal_", StringComparison.Ordinal))
                return "relic";

            switch (def.EquipSlot)
            {
                case EquipmentSlot.Weapon:
                case EquipmentSlot.HiddenWeapon:
                    return "weapon";
                case EquipmentSlot.Armor:
                case EquipmentSlot.Forearm:
                case EquipmentSlot.Arm:
                    return "armor";
                case EquipmentSlot.Headpiece:
                    return "helmet";
                case EquipmentSlot.Feet:
                    return "boots";
                case EquipmentSlot.Gloves:
                    return "gloves";
                case EquipmentSlot.LegShinKnee:
                    return "pants";
                case EquipmentSlot.Shield:
                    return "shield";
                case EquipmentSlot.Ring:
                case EquipmentSlot.Ring2:
                    return "ring";
                case EquipmentSlot.Necklace:
                    return "necklace";
                case EquipmentSlot.Pet:
                    return "pet";
                case EquipmentSlot.ShipWeapon:
                case EquipmentSlot.ShipArmor:
                case EquipmentSlot.ShipModule:
                case EquipmentSlot.ShipRegenAi:
                    return "ship_part";
                case EquipmentSlot.Accessory:
                    return "relic";
                case EquipmentSlot.Backpack:
                    return "generic";
            }

            if (id.StartsWith("mat_", StringComparison.Ordinal) || id.StartsWith("blueprint_", StringComparison.Ordinal))
                return "material";

            switch (def.Category)
            {
                case ItemCategory.Seed:
                    return "seed";
                case ItemCategory.Crop:
                    return "crop";
                case ItemCategory.AnimalProduct:
                    return "animal_product";
                case ItemCategory.Ore:
                    if (id == "res_metals" || id == "res_organic" || id == "res_minerals")
                        return "resource";
                    return "ore";
                case ItemCategory.MonsterDrop:
                    return "monster_drop";
                case ItemCategory.Food:
                    return "food";
                case ItemCategory.ShipPart:
                    return "ship_part";
                case ItemCategory.Consumable:
                    if (id.StartsWith("pot_", StringComparison.Ordinal) || def.HealHp > 0 || def.RestoreMp > 0 || def.CtBoost > 0f)
                        return "potion";
                    return "consumable";
                case ItemCategory.Equipment:
                    return "relic";
                default:
                    return "generic";
            }
        }

        public static string FormatInteger(int value, GameLanguage lang)
        {
            return value.ToString("N0", GetNumberFormat(lang));
        }

        public static string FormatDecimal(float value, int decimals, GameLanguage lang)
        {
            if (float.IsNaN(value) || float.IsInfinity(value))
                return "0";

            int d = Math.Max(0, Math.Min(6, decimals));
            return ((double)value).ToString("N" + d, GetNumberFormat(lang));
        }

        public static string FormatPercent(double pct, GameLanguage lang)
        {
            if (double.IsNaN(pct) || double.IsInfinity(pct))
                return "0";

            return pct.ToString("0.###", GetNumberFormat(lang));
        }

        private static string CleanItemDescriptionText(string rawDesc, ItemDefinition def, GameLanguage lang)
        {
            string s = CleanWhitespace(rawDesc);
            var leadMatch = LeadingDescTagRegex.Match(s);
            if (leadMatch.Success)
            {
                string tag = leadMatch.Groups[1].Value;
                if (tag.IndexOf("colar", StringComparison.OrdinalIgnoreCase) >= 0
                    || tag.IndexOf("tier", StringComparison.OrdinalIgnoreCase) >= 0
                    || IsMetadataTagContent(tag))
                {
                    s = s.Substring(leadMatch.Length).TrimStart();
                }
            }

            bool rewroteSkillBoost = false;
            s = SkillBoostDescRegex.Replace(s, m =>
            {
                rewroteSkillBoost = true;
                string pct = m.Groups[1].Value;
                string skillName = CleanWhitespace(m.Groups[2].Success
                    ? m.Groups[2].Value
                    : m.Groups[3].Value);
                string tail = CleanWhitespace(m.Groups[4].Value);
                return FormatSkillBoostDescription(pct, skillName, tail, lang);
            });

            s = s.Replace("[", string.Empty).Replace("]", string.Empty);
            s = MultiDotRegex.Replace(s, ".");
            s = s.Replace(" .", ".").Replace(" ,", ",");
            s = CleanWhitespace(s);

            if (!string.IsNullOrEmpty(s))
            {
                if (rewroteSkillBoost && lang == GameLanguage.CH
                    && s.EndsWith(".", StringComparison.Ordinal)
                    && s.IndexOf('.') == s.Length - 1)
                {
                    s = s.Substring(0, s.Length - 1) + "。";
                }

                char last = s[s.Length - 1];
                if (last != '.' && last != '!' && last != '?' && last != '。')
                    s += rewroteSkillBoost && lang == GameLanguage.CH ? "。" : ".";
            }

            return s;
        }

        private static string FormatSkillBoostDescription(string pct, string skillName, string tail, GameLanguage lang)
        {
            string phrase = FormatSkillBoostPhrase(pct, skillName, tail, lang);
            switch (lang)
            {
                case GameLanguage.EN: return "Grants " + phrase;
                case GameLanguage.FR: return "Octroie " + phrase;
                case GameLanguage.AL: return "Gewährt " + phrase;
                case GameLanguage.CH: return "赋予 " + phrase;
                case GameLanguage.AR: return "يمنح " + phrase;
                default: return "Concede " + phrase;
            }
        }

        private static string FormatSkillBoostTail(string rawTail, GameLanguage lang)
        {
            string tail = CleanWhitespace(rawTail).TrimEnd('.');
            if (string.IsNullOrEmpty(tail))
                return string.Empty;

            var mpMatch = SkillMpCostTailRegex.Match(tail);
            if (mpMatch.Success)
            {
                string mpPct = mpMatch.Groups[1].Value;
                switch (lang)
                {
                    case GameLanguage.EN: return "and " + mpPct + " skill MP cost";
                    case GameLanguage.FR: return "et " + mpPct + " de coût en MP de la compétence";
                    case GameLanguage.AL: return "und " + mpPct + " MP-Kosten der Fähigkeit";
                    case GameLanguage.CH: return "，且技能 MP 消耗 " + mpPct;
                    case GameLanguage.AR: return "و " + mpPct + " من تكلفة MP للمهارة";
                    default: return "e " + mpPct + " custo de MP da habilidade";
                }
            }

            return tail;
        }

        private static string FormatSkillBoostPhrase(string pct, string skillName, string tail, GameLanguage lang)
        {
            string formattedTail = FormatSkillBoostTail(tail, lang);
            string suffix = string.IsNullOrEmpty(formattedTail)
                ? string.Empty
                : (formattedTail[0] == '，' ? formattedTail : " " + formattedTail);
            switch (lang)
            {
                case GameLanguage.EN:
                    return pct + " power on skill " + skillName + suffix;
                case GameLanguage.FR:
                    return pct + " de puissance sur la compétence " + skillName + suffix;
                case GameLanguage.AL:
                    return pct + " Stärke für die Fähigkeit " + skillName + suffix;
                case GameLanguage.CH:
                    return pct + " 技能威力：" + skillName + suffix;
                case GameLanguage.AR:
                    return pct + " قوة للمهارة " + skillName + suffix;
                default:
                    return pct + " de potência na habilidade " + skillName + suffix;
            }
        }

        private static string NormalizeForComparison(string text)
        {
            if (string.IsNullOrWhiteSpace(text))
                return string.Empty;

            string stripped = ExclusiveWordRegex.Replace(text, " ");
            var sb = new StringBuilder(stripped.Length);
            bool lastWasSpace = false;
            for (int i = 0; i < stripped.Length; i++)
            {
                char c = stripped[i];
                if (char.IsLetterOrDigit(c) || c == '%' || c == '—' || c == '-')
                {
                    sb.Append(char.ToLowerInvariant(c));
                    lastWasSpace = false;
                }
                else if (char.IsWhiteSpace(c) && !lastWasSpace && sb.Length > 0)
                {
                    sb.Append(' ');
                    lastWasSpace = true;
                }
            }
            return sb.ToString().Trim();
        }

        private static int ResolveTierClamped(ItemDefinition def, string lowercaseId)
        {
            int rt = (int)def.RarityTier;
            if (rt >= 1 && rt <= 6)
                return rt;

            if (!string.IsNullOrEmpty(lowercaseId))
            {
                var m = RawTierNumberRegex.Match(lowercaseId);
                if (m.Success && int.TryParse(m.Groups[1].Value, out int parsed) && parsed >= 1 && parsed <= 6)
                    return parsed;
            }

            return 1;
        }

        private static bool IsRawUnityChestName(string raw)
        {
            if (string.IsNullOrWhiteSpace(raw)) return false;
            string low = raw.Trim().ToLowerInvariant();
            return low.StartsWith("socket_chest", StringComparison.Ordinal)
                || low.StartsWith("treasurechest", StringComparison.Ordinal)
                || low.StartsWith("supertreasurechest", StringComparison.Ordinal)
                || low.StartsWith("commontreasurechest", StringComparison.Ordinal)
                || low.StartsWith("chest_", StringComparison.Ordinal)
                || low.StartsWith("prefab_", StringComparison.Ordinal)
                || low.StartsWith("prop_", StringComparison.Ordinal)
                || low.StartsWith("debug_", StringComparison.Ordinal)
                || low.StartsWith("dbg_", StringComparison.Ordinal)
                || low.Contains("super_chest")
                || low.EndsWith("(clone)", StringComparison.Ordinal);
        }

        private static bool IsBareRankName(string text)
        {
            if (string.IsNullOrWhiteSpace(text)) return true;
            return BareRankNames.Contains(text.Trim());
        }

        private static string StripRankTagsAndCleanup(string input)
        {
            if (string.IsNullOrWhiteSpace(input)) return string.Empty;
            string s = CloneSuffixRegex.Replace(input.Trim(), string.Empty);
            for (int i = 0; i < 6; i++)
            {
                string next = RankTagRegex.Replace(s, " ");
                if (string.Equals(next, s, StringComparison.Ordinal))
                    break;
                s = next;
            }
            return CleanWhitespace(s);
        }

        private static string CleanEnemyDisplayName(string input)
        {
            if (string.IsNullOrWhiteSpace(input)) return string.Empty;
            string s = StripRankTagsAndCleanup(input);
            s = UnwrapBalancedParentheses(s);
            s = RemoveUnbalancedParentheses(s);
            return CleanWhitespace(s);
        }

        private static string RemoveUnbalancedParentheses(string input)
        {
            if (string.IsNullOrEmpty(input)) return string.Empty;
            if (input.IndexOf('(') < 0 && input.IndexOf(')') < 0) return input;

            bool[] remove = new bool[input.Length];
            var openStack = new Stack<int>();
            for (int i = 0; i < input.Length; i++)
            {
                char c = input[i];
                if (c == '(')
                {
                    openStack.Push(i);
                }
                else if (c == ')')
                {
                    if (openStack.Count > 0)
                        openStack.Pop();
                    else
                        remove[i] = true;
                }
            }
            while (openStack.Count > 0)
                remove[openStack.Pop()] = true;

            bool anyRemoved = false;
            for (int i = 0; i < remove.Length; i++)
            {
                if (remove[i])
                {
                    anyRemoved = true;
                    break;
                }
            }
            if (!anyRemoved) return input;

            var sb = new StringBuilder(input.Length);
            for (int i = 0; i < input.Length; i++)
            {
                if (!remove[i])
                    sb.Append(input[i]);
            }
            return sb.ToString();
        }

        private static string UnwrapBalancedParentheses(string input)
        {
            string s = CleanWhitespace(input);
            while (s.Length >= 2 && s[0] == '(' && s[s.Length - 1] == ')')
            {
                int depth = 0;
                bool wrapsWhole = true;
                for (int i = 0; i < s.Length; i++)
                {
                    if (s[i] == '(') depth++;
                    else if (s[i] == ')') depth--;
                    if (depth == 0 && i < s.Length - 1)
                    {
                        wrapsWhole = false;
                        break;
                    }
                }
                if (!wrapsWhole) break;
                s = CleanWhitespace(s.Substring(1, s.Length - 2));
            }
            return s;
        }

        private static int FindDashSeparatorIndex(string text, out int sepLen)
        {
            if (!string.IsNullOrEmpty(text) && text.Length >= 3)
            {
                int idx = FindTopLevelSeparator(text, '—');
                if (idx >= 0) { sepLen = 3; return idx; }
                idx = FindTopLevelSeparator(text, '–');
                if (idx >= 0) { sepLen = 3; return idx; }
                idx = FindTopLevelSeparator(text, '-');
                if (idx >= 0) { sepLen = 3; return idx; }
            }
            sepLen = 0;
            return -1;
        }

        private static int FindTopLevelSeparator(string text, char dashChar)
        {
            int depth = 0;
            int limit = text.Length - 3;
            for (int i = 0; i <= limit; i++)
            {
                char c = text[i];
                if (c == '(') { depth++; continue; }
                if (c == ')') { if (depth > 0) depth--; continue; }
                if (depth == 0 && c == ' ' && text[i + 1] == dashChar && text[i + 2] == ' ')
                    return i;
            }
            return -1;
        }

        private static bool IsMetadataTagContent(string content)
        {
            if (string.IsNullOrWhiteSpace(content)) return false;
            string[] parts = content.Split(new[] { '·', '•', '/', ',', '-', '—', '–' }, StringSplitOptions.RemoveEmptyEntries);
            if (parts.Length == 0) return false;

            for (int i = 0; i < parts.Length; i++)
            {
                string p = CleanWhitespace(parts[i]);
                if (string.IsNullOrEmpty(p)) continue;
                if (RawTierTokenRegex.IsMatch(p)) continue;
                if (RarityAndMetaTokens.Contains(p)) continue;
                if (Regex.IsMatch(p, @"^Tier\s*[1-6]$", RegexOptions.IgnoreCase)) continue;
                return false;
            }
            return true;
        }

        private static bool IsParenTierOrRarityTag(string content)
        {
            if (string.IsNullOrWhiteSpace(content)) return false;
            // Require either separator (e.g. "T2 · Raro", "T2 - Raro") or rarity keyword (e.g. "Raro", "Único"),
            // so plain potion tier markers like "Poção de Vida Inicial (T1)" remain legible.
            if (content.IndexOf('·') >= 0 || content.IndexOf('•') >= 0 || content.IndexOf('/') >= 0
                || content.IndexOf('-') >= 0 || content.IndexOf('—') >= 0 || content.IndexOf('–') >= 0)
                return IsMetadataTagContent(content);

            string p = CleanWhitespace(content);
            if (RawTierTokenRegex.IsMatch(p)) return false;
            return IsMetadataTagContent(p);
        }

        private static string TrimTrailingSeparators(string s)
        {
            int end = s.Length;
            while (end > 0)
            {
                char c = s[end - 1];
                if (char.IsWhiteSpace(c) || c == '-' || c == '—' || c == '–' || c == '·' || c == '•')
                    end--;
                else
                    break;
            }
            return s.Substring(0, end);
        }

        private static string ToCleanTitleCaseIfAllCaps(string input)
        {
            if (string.IsNullOrWhiteSpace(input)) return string.Empty;
            bool hasLetter = false;
            bool hasLower = false;
            for (int i = 0; i < input.Length; i++)
            {
                char c = input[i];
                if (char.IsLetter(c))
                {
                    hasLetter = true;
                    if (char.IsLower(c))
                    {
                        hasLower = true;
                        break;
                    }
                }
            }

            if (!hasLetter || hasLower)
                return input;

            string[] words = input.Split(' ');
            var sb = new StringBuilder(input.Length);
            bool capitalizeNext = true;

            for (int w = 0; w < words.Length; w++)
            {
                if (w > 0) sb.Append(' ');
                string word = words[w];
                if (string.IsNullOrEmpty(word)) continue;

                if (word == "—" || word == "–" || word == "-" || word == "·")
                {
                    sb.Append(word);
                    capitalizeNext = true;
                    continue;
                }

                string[] segments = word.Split('-');
                for (int s = 0; s < segments.Length; s++)
                {
                    if (s > 0) sb.Append('-');
                    string seg = segments[s];
                    if (string.IsNullOrEmpty(seg)) continue;

                    if (UppercasePreservedTokens.Contains(seg))
                    {
                        sb.Append(seg.ToUpperInvariant());
                        capitalizeNext = false;
                        continue;
                    }

                    bool isMinor = !capitalizeNext && s == 0 && LowercaseConnectorWords.Contains(seg);
                    if (isMinor)
                    {
                        sb.Append(seg.ToLowerInvariant());
                    }
                    else
                    {
                        string lower = seg.ToLowerInvariant();
                        sb.Append(char.ToUpperInvariant(lower[0]));
                        if (lower.Length > 1)
                            sb.Append(lower.Substring(1));
                    }
                    capitalizeNext = false;
                }
            }

            return sb.ToString();
        }

        private static string CleanWhitespace(string input)
        {
            if (string.IsNullOrWhiteSpace(input)) return string.Empty;
            return MultiSpaceRegex.Replace(input.Trim(), " ");
        }
    }
}
