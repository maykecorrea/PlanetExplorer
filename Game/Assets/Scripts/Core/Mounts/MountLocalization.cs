using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Globalization;
using PlanetDiscover.Core;

namespace PlanetDiscover.Core.Mounts
{
    /// <summary>
    /// Catálogo puro de localização (7 idiomas oficiais: EN, BR, PT, CH, FR, AL, AR)
    /// para o sistema de Montarias Dual-Mode ANU.
    /// Zero dependências de UnityEngine/UnityEditor e zero emojis/glifos Unicode proibidos.
    /// </summary>
    public static class MountLocalization
    {
        private const int LangCount = 7;

        private static readonly Dictionary<string, string[]> Table = BuildTable();
        private static readonly IReadOnlyCollection<string> CachedKeys = BuildSortedKeys(Table);

        /// <summary>Total de chaves registradas no catálogo de montarias.</summary>
        public static int KeyCount => Table.Count;

        /// <summary>Coleção somente leitura e ordenada de todas as chaves registradas.</summary>
        public static IReadOnlyCollection<string> AllKeys => CachedKeys;

        /// <summary>
        /// Obtém a tradução de <paramref name="key"/> para <paramref name="lang"/>.
        /// Nunca retorna nulo ou string vazia.
        /// </summary>
        public static string Get(GameLanguage lang, string key, string fallbackPt = null, string fallbackEn = null)
        {
            bool preferPt = lang == GameLanguage.BR || lang == GameLanguage.PT;

            if (string.IsNullOrEmpty(key))
                return PickNonEmptyFallback(preferPt, fallbackPt, fallbackEn, "?");

            if (Table.TryGetValue(key, out string[] row) && row != null && row.Length == LangCount)
            {
                int idx = ToIndex(lang);
                string direct = row[idx];
                if (!string.IsNullOrEmpty(direct))
                    return direct;

                if (preferPt)
                {
                    if (!string.IsNullOrEmpty(row[1])) return row[1];
                    if (!string.IsNullOrEmpty(row[0])) return row[0];
                }
                else
                {
                    if (!string.IsNullOrEmpty(row[0])) return row[0];
                    if (!string.IsNullOrEmpty(row[1])) return row[1];
                }
            }

            return PickNonEmptyFallback(preferPt, fallbackPt, fallbackEn, key);
        }

        /// <summary>Obtém a tradução usando <see cref="LocalizationCatalog.ActiveLanguage"/>.</summary>
        public static string T(string key, string fallbackPt = null, string fallbackEn = null)
        {
            return Get(LocalizationCatalog.ActiveLanguage, key, fallbackPt, fallbackEn);
        }

        /// <summary>Formata a tradução usando <see cref="LocalizationCatalog.ActiveLanguage"/> de forma segura.</summary>
        public static string Format(string key, string fallbackPt, string fallbackEn, params object[] args)
        {
            return FormatLang(LocalizationCatalog.ActiveLanguage, key, fallbackPt, fallbackEn, args);
        }

        /// <summary>Formata a tradução para <paramref name="lang"/> protegendo contra exceções de formato.</summary>
        public static string FormatLang(GameLanguage lang, string key, string fallbackPt, string fallbackEn, params object[] args)
        {
            string pattern = Get(lang, key, fallbackPt, fallbackEn);
            if (args == null || args.Length == 0)
                return pattern;

            try
            {
                return string.Format(CultureInfo.InvariantCulture, pattern, args);
            }
            catch (FormatException)
            {
                return pattern;
            }
        }

        private static int ToIndex(GameLanguage lang)
        {
            switch (lang)
            {
                case GameLanguage.EN: return 0;
                case GameLanguage.BR: return 1;
                case GameLanguage.PT: return 2;
                case GameLanguage.CH: return 3;
                case GameLanguage.FR: return 4;
                case GameLanguage.AL: return 5;
                case GameLanguage.AR: return 6;
                default: return 1;
            }
        }

        private static string PickNonEmptyFallback(bool preferPt, string fallbackPt, string fallbackEn, string lastResort)
        {
            if (preferPt)
            {
                if (!string.IsNullOrEmpty(fallbackPt)) return fallbackPt;
                if (!string.IsNullOrEmpty(fallbackEn)) return fallbackEn;
            }
            else
            {
                if (!string.IsNullOrEmpty(fallbackEn)) return fallbackEn;
                if (!string.IsNullOrEmpty(fallbackPt)) return fallbackPt;
            }
            return string.IsNullOrEmpty(lastResort) ? "?" : lastResort;
        }

        private static IReadOnlyCollection<string> BuildSortedKeys(Dictionary<string, string[]> table)
        {
            var keys = new string[table.Count];
            table.Keys.CopyTo(keys, 0);
            Array.Sort(keys, StringComparer.Ordinal);
            return new ReadOnlyCollection<string>(keys);
        }

        private static void Add(
            Dictionary<string, string[]> d,
            string key,
            string en,
            string br,
            string pt,
            string ch,
            string fr,
            string al,
            string ar)
        {
            d[key] = new string[LangCount] { en, br, pt, ch, fr, al, ar };
        }

        private static Dictionary<string, string[]> BuildTable()
        {
            var d = new Dictionary<string, string[]>(112, StringComparer.Ordinal);

            // HUD
            Add(d, "mount.hud.mount",
                "Mount", "Montar", "Montar", "骑乘", "Monter", "Aufsteigen", "ركوب");
            Add(d, "mount.hud.dismount",
                "Dismount", "Desmontar", "Desmontar", "下骑", "Descendre", "Absteigen", "ترجل");
            Add(d, "mount.hud.ground",
                "Ground", "Terra", "Solo", "地面", "Sol", "Boden", "الأرض");
            Add(d, "mount.hud.flight",
                "Flight", "Voo", "Voo", "飞行", "Vol", "Flug", "طيران");
            Add(d, "mount.hud.switch_mode",
                "Switch Mode", "Alternar Modo", "Trocar Modo", "切换模式", "Changer de mode", "Modus wechseln", "تبديل الوضع");
            Add(d, "mount.hud.select_title",
                "ANU Mounts", "Montarias ANU", "Montadas ANU", "阿努坐骑", "Montures ANU", "ANU-Reittiere", "مراكب آنو");
            Add(d, "mount.hud.speed_fmt",
                "{0:0} m/s", "{0:0} m/s", "{0:0} m/s", "{0:0} m/s", "{0:0} m/s", "{0:0} m/s", "{0:0} m/s");
            Add(d, "mount.hud.ground_stat",
                "Ground Speed", "Vel. Terra", "Vel. Solo", "地面速度", "Vitesse sol", "Bodentempo", "السرعة الأرضية");
            Add(d, "mount.hud.air_stat",
                "Flight Speed", "Vel. Ar", "Vel. Voo", "飞行速度", "Vitesse vol", "Flugtempo", "سرعة الطيران");
            Add(d, "mount.hud.equipped",
                "Equipped", "Equipada", "Equipada", "已装备", "Équipée", "Ausgerüstet", "مجهز");
            Add(d, "mount.hud.equip",
                "Equip", "Equipar", "Equipar", "装备", "Équiper", "Ausrüsten", "تجهيز");
            Add(d, "mount.hud.close",
                "Close", "Fechar", "Fechar", "关闭", "Fermer", "Schließen", "إغلاق");
            Add(d, "mount.hud.altitude_fmt",
                "{0:0.0} m", "{0:0.0} m", "{0:0.0} m", "{0:0.0} m", "{0:0.0} m", "{0:0.0} m", "{0:0.0} m");
            Add(d, "mount.hud.toggle_hint",
                "[F7] Mount / Dismount", "[F7] Montar / Desmontar", "[F7] Montar / Desmontar", "[F7] 骑乘 / 下骑", "[F7] Monter / Descendre", "[F7] Auf- / Absteigen", "[F7] ركوب / ترجل");
            Add(d, "mount.hud.mode_hint",
                "[F8] Ground / Flight", "[F8] Terra / Voo", "[F8] Solo / Voo", "[F8] 地面 / 飞行", "[F8] Sol / Vol", "[F8] Boden / Flug", "[F8] أرضي / طيران");
            Add(d, "mount.hud.picker_open",
                "Select Mount", "Escolher Montaria", "Escolher Montada", "选择坐骑", "Choisir une monture", "Reittier wählen", "اختيار المركبة");
            Add(d, "mount.hud.winged_badge",
                "WINGED", "ALADA", "ALADA", "飞翼", "AILÉE", "GEFLÜGELT", "مجنح");
            Add(d, "mount.hud.magic_trail_badge",
                "MAGIC TRAIL", "TRILHA MÁGICA", "TRILHO MÁGICO", "魔法足迹", "PISTE MAGIQUE", "MAGIESPUR", "أثر سحري");
            Add(d, "mount.hud.scroll_hint_fmt",
                "Scroll to view all ({0})", "Role para ver todas ({0})", "Desloque para ver todas ({0})", "滚动查看全部 ({0})", "Défilez pour tout voir ({0})", "Scrollen für alle ({0})", "مرر لعرض الكل ({0})");

            // Roles / Arquétipos
            Add(d, "mount.role.ground_vehicle",
                "Ground Hover Vehicle", "Veículo Antigravidade", "Viatura Antigravidade", "反重力地面载具", "Véhicule antigravité", "Antigrav-Bodenfahrzeug", "مركبة أرضية مضادة للجاذبية");
            Add(d, "mount.role.ground_creature",
                "BioTech Ground Strider", "Criatura BioTech Terrestre", "Criatura BioTech de Solo", "生化地面坐骑", "Créature BioTech terrestre", "BioTech-Bodenkreatur", "كائن حيوي أرضي");
            Add(d, "mount.role.air_vehicle",
                "Aerial Hover Skiff", "Nave Skiff Aérea", "Esquife Aéreo", "浮空飞行艇", "Esquif aérien", "Antigrav-Flugskiff", "زورق جوي طائر");
            Add(d, "mount.role.air_creature",
                "BioTech Winged Mount", "Criatura BioTech Alada", "Criatura BioTech Voadora", "生化飞翼坐骑", "Créature BioTech ailée", "BioTech-Flugkreatur", "كائن حيوي مجنح");

            // Nomes das 14 montarias únicas ANU / Google Drive
            Add(d, "mount.name.zephyr",
                "Zephyr Speeder", "Zéfiro", "Zéfiro", "西风号", "Zéphyr", "Zephir", "زيفير");
            Add(d, "mount.name.khor_lupine",
                "Khor-Lupine", "Khor-Lupino", "Khor-Lupino", "科尔狼骑", "Khor-Lupin", "Khor-Lupin", "خور-لوبين");
            Add(d, "mount.name.solaris_skiff",
                "Solaris Skiff", "Solaris Skiff", "Esquife Solaris", "曜阳浮艇", "Esquif Solaris", "Solaris-Skiff", "سولاريس سكف");
            Add(d, "mount.name.draco_seraph",
                "Draco-Seraph", "Draco-Serafim", "Draco-Serafim", "炽翼龙骑", "Draco-Séraphin", "Draco-Seraph", "دراكو سيراف");
            Add(d, "mount.name.nebula_pegasus",
                "Nebula Pegasus", "Pégaso Nebular", "Pégaso Nebular", "星云天马", "Pégase Nébulaire", "Nebel-Pegasus", "بيغاسوس السديم");
            Add(d, "mount.name.chrono_prism_steed",
                "Chrono-Prism Steed", "Corcel Crono-Prisma", "Corcel Crono-Prisma", "时棱战驹", "Destrier Chrono-Prisme", "Chrono-Prisma-Ross", "جواد المنشور الزمني");
            Add(d, "mount.name.mycelium_stag",
                "Mycelium Stag", "Cervo Micélio", "Cervo Micélio", "菌丝灵鹿", "Cerf Mycélium", "Myzel-Hirsch", "أيل الفطريات المضيء");
            Add(d, "mount.name.solar_comet_steed",
                "Solar Comet Steed", "Corcel Cometa Solar", "Corcel Cometa Solar", "日彗烈驹", "Destrier Comète Solaire", "Sonnenkometen-Ross", "جواد المذنب الشمسي");
            Add(d, "mount.name.void_prism_drill",
                "Void-Prism Drill", "Broca Prisma do Vazio", "Perfura-Vazio Prismática", "虚棱钻梭", "Foreuse Prisme du Vide", "Leere-Prismenbohrer", "حفارة منشور الفراغ");
            Add(d, "mount.name.eclipse_strider",
                "Eclipse Strider", "Andarilho do Eclipse", "Passador do Eclipse", "日蚀行者", "Arpenteur d'Éclipse", "Finsternis-Schreiter", "جوال الكسوف");
            Add(d, "mount.name.spectral_aurora_steed",
                "Spectral Aurora Steed", "Corcel Aurora Espectral", "Corcel Aurora Espectral", "极光幻驹", "Destrier Aurore Spectrale", "Spektrales Polarlicht-Ross", "جواد الشفق الطيفي");
            Add(d, "mount.name.cosmic_macaw",
                "Cosmic Macaw", "Arara Cósmica", "Arara Cósmica", "星穹金刚鹦鹉", "Ara Cosmique", "Kosmischer Ara", "مكاو كوني");
            Add(d, "mount.name.capy_serafim",
                "Capy-Seraph", "Capy-Serafim", "Capy-Serafim", "圣翼水豚", "Capy-Séraphin", "Capy-Seraph", "كابي سيراف");
            Add(d, "mount.name.astral_siren_leviathan",
                "Astral Siren Leviathan", "Leviatã Sereia Astral", "Leviatã Sereia Astral", "星海塞壬利维坦", "Léviathan Sirène Astrale", "Astraler Sirenen-Leviathan", "ليفياثان الحورية النجمية");

            // Assinaturas VFX das 14 montarias
            Add(d, "mount.vfx.default",
                "Signature ANU anti-gravity glow with reactive motion trails.",
                "Brilho antigravidade ANU exclusivo com trilhas reativas ao movimento.",
                "Brilho antigravidade ANU exclusivo com trilhos reativos ao movimento.",
                "阿努专属反重力辉光与动态轨迹。",
                "Lueur antigravité ANU exclusive avec traînées réactives.",
                "Exklusiver ANU-Antigrav-Glanz mit reaktiven Bewegungsspuren.",
                "توهج آنو المضاد للجاذبية مع مسارات حركة تفاعلية.");
            Add(d, "mount.vfx.zephyr",
                "Cyan anti-gravity thrust plumes leaving glowing hex-circuit pads beneath the hull.",
                "Jatos ciano antigravidade projetando plataformas de circuito hexagonal sob o casco.",
                "Jatos ciano antigravidade projetando plataformas de circuito hexagonal sob o casco.",
                "青色反重力尾焰，在机身下投射六边形电路踏板。",
                "Propulseurs cyan antigravité projetant des dalles hexagonales lumineuses sous la coque.",
                "Cyanfarbene Antigrav-Düsen projizieren leuchtende Sechseck-Felder unter den Rumpf.",
                "نفاثات سماوية مضادة للجاذبية ترسم منصات دوائر سداسية متوهجة تحت الهيكل.");
            Add(d, "mount.vfx.khor_lupine",
                "Cobalt cyber-halo and luminous runic stepping discs forged beneath every stride.",
                "Halo cibernético cobalto e discos rúnicos luminosos forjados a cada passada.",
                "Halo cibernético cobalto e discos rúnicos luminosos forjados a cada passada.",
                "钴蓝生化光环，每次奔跃都在脚下凝出符文踏盘。",
                "Halo cyber cobalt et disques runiques lumineux forgés à chaque foulée.",
                "Kobaltblauer Cyber-Halo und leuchtende Runenplatten unter jedem Schritt.",
                "هالة سيبرانية زرقاء وأقراص رونية مضيئة تتشكل تحت كل خطوة.");
            Add(d, "mount.vfx.solaris_skiff",
                "Golden clockwork sails carving dual solar ribbons with twin cerulean thrusters.",
                "Velas douradas mecânicas desenhando fitas solares duplas com propulsores cerúleos.",
                "Velas douradas mecânicas desenhando fitas solares duplas com propulsores cerúleos.",
                "金色发条帆翼划出双道曜阳流光，并伴随蔚蓝尾推。",
                "Voiles d'horlogerie dorées traçant des rubans solaires avec doubles réacteurs céruléens.",
                "Goldene Uhrwerksegel ziehen doppelte Sonnenbänder mit himmelblauen Triebwerken.",
                "أشرعة ميكانيكية ذهبية ترسم أشرطة شمسية مزدوجة مع دافعات زرقاء سماوية.");
            Add(d, "mount.vfx.draco_seraph",
                "Glacial seraph wings shedding frost-crystal feathers and pale gold halo rings.",
                "Asas serafins glaciais soltando penas de cristal gelado e anéis dourados pálidos.",
                "Asas serafins glaciais soltando penas de cristal gelado e anéis dourados pálidos.",
                "寒霜炽翼洒下冰晶羽光，环绕淡金神圣光环。",
                "Ailes séraphiques glaciales semant des plumes de cristal et des anneaux d'or pâle.",
                "Eisige Seraph-Flügel verstreuen Kristallfedern und blassgoldene Halo-Ringe.",
                "أجنحة سيرافية جليدية تنثر ريشا بلوريا وحلقات هالة ذهبية شاحبة.");
            Add(d, "mount.vfx.nebula_pegasus",
                "Starlit violet wings trailing aurora ribbons, rose sparks, and twin nebula rings.",
                "Asas violetas estelares deixando fitas de aurora, faíscas rosadas e anéis nebulares.",
                "Asas violetas estelares deixando fitas de aurora, faíscas rosadas e anéis nebulares.",
                "星紫羽翼拖曳极光绸带、玫瑰星火与双层星云光环。",
                "Ailes violettes étoilées laissant des rubans d'aurore, des étincelles roses et des anneaux nébulaires.",
                "Sternviolette Flügel ziehen Polarlichtbänder, rosige Funken und doppelte Nebelringe.",
                "أجنحة بنفسجية نجمية تجر أشرطة شفق وشرارات وردية وحلقتين سديميتين.");
            Add(d, "mount.vfx.chrono_prism_steed",
                "Astrolabe magic stepping rings and prismatic crystal sparks synced to every hoofbeat.",
                "Anéis mágicos de astrolábio e faíscas prismáticas sincronizados a cada casco.",
                "Anéis mágicos de astrolábio e faíscas prismáticas sincronizados a cada casco.",
                "每次蹄落皆唤醒星盘时环与棱镜晶尘踏空而行。",
                "Anneaux magiques d'astrolabe et étincelles prismatiques rythmés à chaque sabot.",
                "Magische Astrolabium-Ringe und Prismenfunken entstehen unter jedem Hufschlag.",
                "حلقات أسطرلاب سحرية وشرارات منشورية تتناغم مع كل وقع حافر.");
            Add(d, "mount.vfx.mycelium_stag",
                "Bioluminescent mint spore blooms and lavender dew rings blossoming under each step.",
                "Esporos bioluminescentes menta e anéis de orvalho lavanda florescendo a cada passo.",
                "Esporos bioluminescentes menta e anéis de orvalho lavanda florescendo a cada passo.",
                "薄荷荧光孢子与薰衣草露环在足下层层绽放。",
                "Éclosions de spores menthe bioluminescentes et anneaux lavande sous chaque pas.",
                "Biolumineszente Minzsporen und Lavendelringe blühen unter jedem Schritt auf.",
                "أبواغ نعناعية متوهجة حيويا وحلقات ندى لافندر تزهر تحت كل خطوة.");
            Add(d, "mount.vfx.solar_comet_steed",
                "Molten comet embers underfoot paired with fiery crimson-gold rear thruster plumes.",
                "Brasas de cometa derretido sob os cascos com plumas propulsoras rubro-douradas.",
                "Brasas de cometa derretido sob os cascos com plumas propulsoras rubro-douradas.",
                "熔火彗星余烬化作踏板，尾后喷涌赤金烈焰推进流。",
                "Braises de comète en fusion sous les sabots avec panaches propulseurs rouge et or.",
                "Geschmolzene Kometenglut unter den Hufen samt feurig rotgoldenen Schubfahnen.",
                "جمر مذنب منصهر تحت الحوافر مع أعمدة دفع قرمزية وذهبية متأججة.");
            Add(d, "mount.vfx.void_prism_drill",
                "Hexagonal void-prism stepping discs, rear warp plume, and a triple golden crown halo.",
                "Discos hexagonais do vazio, jato warp traseiro e halo triplo de coroa dourada.",
                "Discos hexagonais do vazio, jato warp traseiro e halo triplo de coroa dourada.",
                "六角虚棱踏盘与跃迁尾焰，环绕三重鎏金皇冠光环。",
                "Disques hexagonaux du vide, panache de propulsion et triple couronne dorée orbitante.",
                "Sechseckige Leere-Prismenplatten, Warp-Schubfahne und dreifacher goldener Kronen-Halo.",
                "أقراص فراغ منشورية سداسية ونفاث خلفي وهالة تاج ذهبي ثلاثية مدارية.");
            Add(d, "mount.vfx.eclipse_strider",
                "Solar eclipse corona stepping rings framed by dark-umbra embers and twin eclipse halos.",
                "Anéis de coroa do eclipse solar com brasas sombrias e halos duplos de eclipse.",
                "Anéis de coroa do eclipse solar com brasas sombrias e halos duplos de eclipse.",
                "日蚀日冕光环托起每一步，伴随暗影余烬与双层日蚀环。",
                "Anneaux de couronne d'éclipse solaire, braises d'ombre et double halo d'éclipse.",
                "Sonnenfinsternis-Koronaringe, Schattenglut und doppelte Eklipse-Halos.",
                "حلقات هالة كسوف شمسي مع جمر ظل قاتم وهالتين مزدوجتين للكسوف.");
            Add(d, "mount.vfx.spectral_aurora_steed",
                "Flowing emerald-orchid aurora ribbons cascading across glowing arcane stepping discs.",
                "Fitas fluidas de aurora esmeralda-orquídea sobre discos arcanos luminosos.",
                "Fitas fluidas de aurora esmeralda-orquídea sobre discos arcanos luminosos.",
                "翡翠兰紫极光丝带流泻，脚下浮现发光奥术踏盘。",
                "Rubans d'aurore émeraude-orchidée flottant sur des disques arcaniques lumineux.",
                "Fließende Smaragd-Orchidee-Polarlichtbänder über leuchtenden arkanen Trittscheiben.",
                "أشرطة شفق زمردية وأرجوانية تنساب فوق أقراص سحرية مضيئة.");
            Add(d, "mount.vfx.cosmic_macaw",
                "Vibrant sapphire-scarlet winged plumes releasing golden starlight feathers in flight.",
                "Asas vibrantes safira-escarlate soltando penas douradas estelares em pleno voo.",
                "Asas vibrantes safira-escarlate soltando penas douradas estelares em pleno voo.",
                "宝石蓝与绯红双翼振翅洒下璀璨金色星羽轨迹。",
                "Ailes saphir-écarlate libérant des plumes d'étoiles dorées en plein vol.",
                "Lebhafte Saphir-Scharlach-Flügel verstreuen goldene Sternfedern im Flug.",
                "أجنحة ياقوتية وقرمزية نابضة تنثر ريشا نجميا ذهبيا أثناء الطيران.");
            Add(d, "mount.vfx.capy_serafim",
                "Stained-glass emerald and ruby wings streaming cathedral-gold light and sacred halos.",
                "Asas de vitral esmeralda e rubi projetando luz dourada de catedral e halos sagrados.",
                "Asas de vitral esmeralda e rubi projetando luz dourada de catedral e halos sagrados.",
                "翡翠红宝石彩绘玻璃双翼流泻圣金辉光与神圣双环。",
                "Ailes vitrail émeraude et rubis diffusant une lumière or cathédrale et des halos sacrés.",
                "Buntglas-Flügel in Smaragd und Rubin strömen Kathedralengold und heilige Halos aus.",
                "أجنحة زجاج ملون من الزمرد والياقوت تفيض بضوء ذهبي مهيب وهالات مقدسة.");
            Add(d, "mount.vfx.astral_siren_leviathan",
                "Starlight water ripples, nebula stepping discs, and a triple orbiting galaxy halo.",
                "Ondas aquáticas estelares, discos nebulares e halo galáctico triplo em órbita.",
                "Ondas aquáticas estelares, discos nebulares e halo galáctico triplo em órbita.",
                "星光水纹与星云踏盘交织，三重银河光环环绕游弋。",
                "Ondes d'eau stellaire, disques nébulaires et triple halo galactique en orbite.",
                "Sternenlicht-Wasserwellen, Nebel-Trittscheiben und ein dreifacher Galaxien-Halo.",
                "تموجات ماء نجمي وأقراص سديمية وهالة مجرة ثلاثية تدور في الفلك.");

            // Nomes curtos das trilhas VFX
            Add(d, "mount.vfx.trail.hex",
                "Hex Circuit", "Circuito Hex", "Circuito Hex", "六边形电路", "Circuit Hex", "Sechseck-Kreis", "دائرة سداسية");
            Add(d, "mount.vfx.trail.runic",
                "Runic Discs", "Discos Rúnicos", "Discos Rúnicos", "符文踏盘", "Disques Runiques", "Runenscheiben", "أقراص رونية");
            Add(d, "mount.vfx.trail.clockwork",
                "Clockwork Wake", "Engrenagem Solar", "Engrenagem Solar", "发条曜痕", "Sillage Horloger", "Uhrwerksspur", "أثر ميكانيكي شمسي");
            Add(d, "mount.vfx.trail.frost",
                "Frost Wake", "Cristal Glacial", "Cristal Glacial", "冰晶余痕", "Sillage Glacial", "Frostkristallspur", "أثر بلوري جليدي");
            Add(d, "mount.vfx.trail.nebula",
                "Nebula Ripple", "Bruma Nebular", "Bruma Nebular", "星云涟漪", "Onde Nébulaire", "Nebelwelle", "تموج سديمي");
            Add(d, "mount.vfx.trail.astrolabe",
                "Astrolabe Rings", "Anéis de Astrolábio", "Anéis de Astrolábio", "星盘时环", "Anneaux d'Astrolabe", "Astrolabium-Ringe", "حلقات الأسطرلاب");
            Add(d, "mount.vfx.trail.spore",
                "Spore Bloom", "Esporos Biolum.", "Esporos Biolum.", "菌孢绽放", "Floraison de Spores", "Sporenblüte", "تفتح الأبواغ");
            Add(d, "mount.vfx.trail.magma",
                "Magma Wake", "Pegadas de Magma", "Pegadas de Magma", "熔火足印", "Sillage de Magma", "Magmaspur", "أثر الحمم");
            Add(d, "mount.vfx.trail.void",
                "Void Shards", "Prismas do Vazio", "Prismas do Vazio", "虚棱碎晶", "Éclats du Vide", "Leere-Splitter", "شظايا الفراغ");
            Add(d, "mount.vfx.trail.eclipse",
                "Eclipse Rings", "Anéis de Eclipse", "Anéis de Eclipse", "日蚀光环", "Anneaux d'Éclipse", "Eklipse-Ringe", "حلقات الكسوف");
            Add(d, "mount.vfx.trail.aurora",
                "Aurora Ribbon", "Fita de Aurora", "Fita de Aurora", "极光绸带", "Ruban d'Aurore", "Polarlichtband", "شريط الشفق");
            Add(d, "mount.vfx.trail.starlight",
                "Starlight Ripples", "Ondas Estelares", "Ondas Estelares", "星光水纹", "Ondes Stellaires", "Sternenwellen", "تموجات نجمية");
            Add(d, "mount.vfx.trail.feather",
                "Golden Feathers", "Penas Douradas", "Penas Douradas", "金羽流光", "Plumes Dorées", "Goldene Federn", "ريش ذهبي");
            Add(d, "mount.vfx.trail.cyber",
                "Prismatic Stream", "Fluxo Prismático", "Fluxo Prismático", "棱彩流光", "Flux Prismatique", "Prismenstrom", "تيار منشوري");

            // Showcase / Vitrine de Montarias
            Add(d, "mount.showcase.title",
                "MOUNTS", "MONTARIAS", "MONTADAS", "坐骑展厅", "MONTURES", "REITTIERE", "المراكب");
            Add(d, "mount.showcase.filter_all",
                "All", "Todas", "Todas", "全部", "Toutes", "Alle", "الكل");
            Add(d, "mount.showcase.filter_ground",
                "Ground", "Terra", "Solo", "地面", "Sol", "Boden", "أرضي");
            Add(d, "mount.showcase.filter_air",
                "Air", "Voo", "Voo", "飞行", "Vol", "Flug", "جوي");
            Add(d, "mount.showcase.filter_wings",
                "Wings", "Asas", "Asas", "飞翼", "Ailes", "Flügel", "أجنحة");
            Add(d, "mount.showcase.filter_magic",
                "Magic Ground", "Chão Mágico", "Solo Mágico", "魔法踏空", "Sol Magique", "Magieboden", "أرض سحرية");
            Add(d, "mount.showcase.back",
                "Back", "Voltar", "Voltar", "返回", "Retour", "Zurück", "رجوع");
            Add(d, "mount.showcase.back_menu",
                "Back to Menu", "Voltar ao Menu", "Voltar ao Menu", "返回菜单", "Retour au Menu", "Zurück zum Menü", "العودة للقائمة");
            Add(d, "mount.showcase.mode_ground",
                "GROUND", "TERRA", "SOLO", "地面", "SOL", "BODEN", "أرضي");
            Add(d, "mount.showcase.mode_flight",
                "FLIGHT", "VOO", "VOO", "飞行", "VOL", "FLUG", "طيران");
            Add(d, "mount.showcase.speed_idle",
                "IDLE", "PARADO", "PARADO", "待机", "REPOS", "RUHE", "سكون");
            Add(d, "mount.showcase.speed_gallop",
                "GALLOP", "GALOPE", "GALOPE", "疾驰", "GALOP", "GALOPP", "عدو");
            Add(d, "mount.showcase.speed_turbo",
                "TURBO", "TURBO", "TURBO", "极速", "TURBO", "TURBO", "توربو");
            Add(d, "mount.showcase.spin_toggle",
                "AUTO SPIN", "GIRO 360", "GIRO 360", "自动旋转", "ROTATION AUTO", "AUTO-DREHEN", "دوران تلقائي");
            Add(d, "mount.showcase.spin_360",
                "SPIN 360", "GIRAR 360", "RODAR 360", "360旋转", "TOURNER 360", "360 DREHEN", "تدوير 360");
            Add(d, "mount.showcase.reset_cam",
                "RESET", "RESET", "REPOR", "重置", "RESET", "RESET", "إعادة");
            Add(d, "mount.showcase.drag_hint",
                "Drag to orbit 360  |  Scroll to zoom",
                "Arraste para girar 360  |  Scroll para zoom",
                "Arraste para rodar 360  |  Scroll para zoom",
                "拖动360旋转  |  滚轮缩放",
                "Glissez pour tourner 360  |  Molette pour zoomer",
                "Ziehen für 360-Drehung  |  Scrollen zum Zoomen",
                "اسحب للتدوير 360  |  مرر للتكبير");
            Add(d, "mount.showcase.stage_hint",
                "Drag to orbit 360  |  Scroll to zoom",
                "Arraste para girar 360  |  Scroll para zoom",
                "Arraste para rodar 360  |  Scroll para zoom",
                "拖动360旋转  |  滚轮缩放",
                "Glissez pour tourner 360  |  Molette pour zoomer",
                "Ziehen für 360-Drehung  |  Scrollen zum Zoomen",
                "اسحب للتدوير 360  |  مرر للتكبير");
            Add(d, "mount.showcase.test_field",
                "TEST IN FIELD", "TESTAR EM CAMPO", "TESTAR NO CAMPO", "实地测试", "TESTER SUR LE TERRAIN", "IM FELD TESTEN", "اختبار في الميدان");
            Add(d, "mount.showcase.test_in_field",
                "TEST IN FIELD", "TESTAR EM CAMPO", "TESTAR NO CAMPO", "实地测试", "TESTER SUR LE TERRAIN", "IM FELD TESTEN", "اختبار في الميدان");
            Add(d, "mount.showcase.equip",
                "EQUIP", "EQUIPAR", "EQUIPAR", "装备", "ÉQUIPER", "AUSRÜSTEN", "تجهيز");
            Add(d, "mount.showcase.equipped",
                "EQUIPPED", "EQUIPADA", "EQUIPADA", "已装备", "ÉQUIPÉE", "AUSGERÜSTET", "مجهز");
            Add(d, "mount.showcase.vfx_label",
                "VFX SIGNATURE", "ASSINATURA VFX", "ASSINATURA VFX", "特效特征", "SIGNATURE VFX", "VFX-SIGNATUR", "بصمة المؤثرات");
            Add(d, "mount.showcase.vfx_title",
                "VFX SIGNATURE", "ASSINATURA VFX", "ASSINATURA VFX", "特效特征", "SIGNATURE VFX", "VFX-SIGNATUR", "بصمة المؤثرات");
            Add(d, "mount.showcase.stat_ground",
                "Ground Speed", "Vel. Terra", "Vel. Solo", "地面速度", "Vitesse sol", "Bodentempo", "السرعة الأرضية");
            Add(d, "mount.showcase.stat_flight",
                "Flight Speed", "Vel. Ar", "Vel. Voo", "飞行速度", "Vitesse vol", "Flugtempo", "سرعة الطيران");
            Add(d, "mount.showcase.stat_altitude",
                "Flight Altitude", "Altitude Voo", "Altitude de Voo", "飞行高度", "Altitude de vol", "Flughöhe", "ارتفاع الطيران");
            Add(d, "mount.showcase.stat_tilt",
                "Max Tilt", "Inclinação", "Inclinação", "最大倾角", "Inclinaison max", "Max. Neigung", "أقصى ميل");
            Add(d, "mount.showcase.stat_transition",
                "Transition", "Transição", "Transição", "切换耗时", "Transition", "Übergang", "زمن التحول");

            // Tags / Especialidades
            Add(d, "mount.tag.ground_spec",
                "GROUND", "TERRA", "SOLO", "地面", "SOL", "BODEN", "أرضي");
            Add(d, "mount.tag.air_spec",
                "AIR", "AR", "AR", "空域", "AIR", "LUFT", "جوي");
            Add(d, "mount.tag.no_wheels_antigrav",
                "Wheelless Anti-Gravity", "Sem Rodas / Antigravidade", "Sem Rodas / Antigrav.", "无轮反重力", "Sans roues / Antigravité", "Radlos / Antigrav", "بلا عجلات / مضاد للجاذبية");
            Add(d, "mount.tag.biotech_anu",
                "ANU BioTech", "BioTech ANU", "BioTech ANU", "阿努生化科技", "BioTech ANU", "ANU-BioTech", "تقنية آنو الحيوية");
            Add(d, "mount.tag.winged",
                "WINGS", "ASAS", "ASAS", "飞翼", "AILES", "FLÜGEL", "أجنحة");
            Add(d, "mount.tag.magic_trail",
                "MAGIC TRAIL", "TRILHA MÁGICA", "TRILHO MÁGICO", "魔法足迹", "PISTE MAGIQUE", "MAGIESPUR", "أثر سحري");
            Add(d, "mount.tag.magic_ground",
                "MAGIC GROUND", "CHÃO MÁGICO", "SOLO MÁGICO", "魔法踏空", "SOL MAGIQUE", "MAGIEBODEN", "أرض سحرية");

            // Mensagens de estado
            Add(d, "mount.msg.mounted",
                "Mount engaged.", "Montaria ativada.", "Montada ativada.", "已启动坐骑。", "Monture activée.", "Reittier aktiviert.", "تم تفعيل المركبة.");
            Add(d, "mount.msg.dismounted",
                "Dismounted.", "Você desmontou.", "Desmontou.", "已离开坐骑。", "Monture désactivée.", "Abgestiegen.", "تم الترجل.");
            Add(d, "mount.msg.mode_ground",
                "Ground Hover mode active.", "Modo Terra (hover) ativo.", "Modo Solo (planagem) ativo.", "已切换至地面悬浮模式。", "Mode vol rasant au sol actif.", "Bodenschwebemodus aktiv.", "وضع التحليق الأرضي نشط.");
            Add(d, "mount.msg.mode_flight",
                "Flight mode active.", "Modo Voo ativo.", "Modo de Voo ativo.", "已切换至飞行模式。", "Mode vol actif.", "Flugmodus aktiv.", "وضع الطيران نشط.");
            Add(d, "mount.msg.not_allowed",
                "Mounts cannot be used in this zone.", "Montarias não são permitidas nesta área.", "Não é permitido usar montadas nesta zona.", "当前区域禁止使用坐骑。", "Les montures sont interdites dans cette zone.", "Reittiere sind in diesem Bereich gesperrt.", "لا يُسمح باستخدام المراكب في هذه المنطقة.");
            Add(d, "mount.msg.equipped_fmt",
                "Equipped: {0}", "Equipada: {0}", "Montada equipada: {0}", "已装备：{0}", "Équipée : {0}", "Ausgerüstet: {0}", "تم التجهيز: {0}");
            Add(d, "mount.msg.blocked_combat",
                "In combat: cannot mount ({0}s)",
                "Em combate: não é possível montar ({0}s)",
                "Em combate: não é possível montar ({0}s)",
                "战斗中：无法上坐骑 ({0}s)",
                "En combat : impossible de monter ({0}s)",
                "Im Kampf: Aufsitzen nicht möglich ({0}s)",
                "في القتال: لا يمكن الركوب ({0}s)");
            Add(d, "mount.msg.blocked_combat_now",
                "In combat: cannot mount right now",
                "Em combate: não é possível montar agora",
                "Em combate: não é possível montar agora",
                "战斗中：现在无法上坐骑",
                "En combat : impossible de monter maintenant",
                "Im Kampf: Aufsitzen jetzt nicht möglich",
                "في القتال: لا يمكن الركوب الآن");
            Add(d, "mount.msg.knocked_off",
                "Knocked off your mount! ({0}% chance from damage taken)",
                "Derrubado da montaria! ({0}% de chance pelo dano recebido)",
                "Derrubado da montaria! ({0}% de chance pelo dano recebido)",
                "被击落坐骑！（受击掉落概率 {0}%）",
                "Déséquilibré de votre monture ! ({0}% de chance selon les dégâts reçus)",
                "Vom Reittier abgeworfen! ({0}% Chance durch erlittenen Schaden)",
                "تم إسقاطك عن المركبة! (احتمال {0}% حسب الضرر)");
            Add(d, "mount.hud.combat_locked",
                "COMBAT", "COMBATE", "COMBATE", "战斗", "COMBAT", "KAMPF", "قتال");

            return d;
        }
    }
}
