using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using PlanetDiscover.Core;

namespace PlanetDiscover.Core.SquadBattle
{
    /// <summary>
    /// Catálogo puro de localização (7 idiomas oficiais: EN, BR, PT, CH, FR, AL, AR)
    /// para Conquista Planetária, RTS SquadBattle, Base Arconde e Planetas Secretos.
    /// Zero dependências de UnityEngine/UnityEditor e zero glifos/emojis Unicode proibidos.
    /// </summary>
    public static partial class ConquestLocalization
    {
        private const int LangCount = 7;

        private static readonly Dictionary<string, string[]> Table = BuildTable();
        private static readonly IReadOnlyCollection<string> CachedKeys = BuildSortedKeys(Table);

        /// <summary>Total de chaves registradas no catálogo.</summary>
        public static int KeyCount => Table.Count;

        /// <summary>Lista somente leitura e ordenada de todas as chaves registradas.</summary>
        public static IReadOnlyCollection<string> AllKeys => CachedKeys;

        /// <summary>Código curto do idioma ativo em <see cref="LocalizationCatalog.ActiveLanguage"/>.</summary>
        public static string CurrentLangCode()
        {
            switch (LocalizationCatalog.ActiveLanguage)
            {
                case GameLanguage.EN: return "en";
                case GameLanguage.BR: return "br";
                case GameLanguage.PT: return "pt";
                case GameLanguage.CH: return "ch";
                case GameLanguage.FR: return "fr";
                case GameLanguage.AL: return "al";
                case GameLanguage.AR: return "ar";
                default: return "br";
            }
        }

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
                return string.Format(pattern, args);
            }
            catch (FormatException)
            {
                return pattern;
            }
        }

        /// <summary>
        /// Obtém a tradução de <paramref name="key"/> no idioma ativo, usando <paramref name="all7"/>
        /// (ordem EN, BR, PT, CH, FR, AL, AR) como fallback completo de 7 idiomas quando a chave não estiver registrada.
        /// Nunca retorna nulo ou string vazia.
        /// </summary>
        public static string T(string key, string[] all7)
        {
            return Get(LocalizationCatalog.ActiveLanguage, key, all7);
        }

        /// <summary>
        /// Obtém a tradução de <paramref name="key"/> para <paramref name="lang"/>, usando <paramref name="all7"/>
        /// (ordem EN, BR, PT, CH, FR, AL, AR) como fallback completo de 7 idiomas quando a chave não estiver registrada.
        /// Nunca retorna nulo ou string vazia.
        /// </summary>
        public static string Get(GameLanguage lang, string key, string[] all7)
        {
            bool hasAll7 = all7 != null && all7.Length == LangCount;
            string fallbackEn = hasAll7 ? all7[0] : null;
            string fallbackPt = hasAll7
                ? (lang == GameLanguage.PT && !string.IsNullOrEmpty(all7[2]) ? all7[2] : all7[1])
                : null;

            if (!string.IsNullOrEmpty(key) && Table.TryGetValue(key, out string[] row) && row != null && row.Length == LangCount)
            {
                int idx = ToIndex(lang);
                if (!string.IsNullOrEmpty(row[idx]))
                    return row[idx];

                if (hasAll7 && !string.IsNullOrEmpty(all7[idx]))
                    return all7[idx];

                return Get(lang, key, fallbackPt, fallbackEn);
            }

            if (hasAll7)
            {
                string picked = PickForLanguage(lang, all7[0], all7[1], all7[2], all7[3], all7[4], all7[5], all7[6]);
                if (!string.IsNullOrEmpty(picked) && picked != "?")
                    return picked;
            }

            return Get(lang, key, fallbackPt, fallbackEn);
        }

        /// <summary>
        /// Seleciona o texto para <see cref="LocalizationCatalog.ActiveLanguage"/> entre os 7 idiomas oficiais
        /// (EN, BR, PT, CH, FR, AL, AR), sem nunca retornar nulo ou string vazia.
        /// </summary>
        public static string PickForLanguage(
            string en,
            string br,
            string pt,
            string ch,
            string fr,
            string al,
            string ar)
        {
            return PickForLanguage(LocalizationCatalog.ActiveLanguage, en, br, pt, ch, fr, al, ar);
        }

        /// <summary>
        /// Seleciona o texto exato para <paramref name="lang"/> entre os 7 idiomas oficiais
        /// (EN, BR, PT, CH, FR, AL, AR), com fallback seguro sem nunca retornar nulo ou string vazia.
        /// </summary>
        public static string PickForLanguage(
            GameLanguage lang,
            string en,
            string br,
            string pt,
            string ch,
            string fr,
            string al,
            string ar)
        {
            string direct;
            switch (lang)
            {
                case GameLanguage.EN: direct = en; break;
                case GameLanguage.BR: direct = br; break;
                case GameLanguage.PT: direct = pt; break;
                case GameLanguage.CH: direct = ch; break;
                case GameLanguage.FR: direct = fr; break;
                case GameLanguage.AL: direct = al; break;
                case GameLanguage.AR: direct = ar; break;
                default: direct = br; break;
            }

            if (!string.IsNullOrEmpty(direct))
                return direct;

            bool preferPt = lang == GameLanguage.BR || lang == GameLanguage.PT;
            if (preferPt)
                return PickFirstNonEmpty(br, pt, en, ch, fr, al, ar);

            return PickFirstNonEmpty(en, br, pt, ch, fr, al, ar);
        }

        /// <summary>Localiza o nome de uma unidade pela chave dinâmica <c>unit.{unitId}</c> no idioma ativo.</summary>
        public static string LocalizeUnitName(string unitId, string fallbackPt = null, string fallbackEn = null)
        {
            return LocalizeByPrefix(LocalizationCatalog.ActiveLanguage, "unit.", unitId, fallbackPt, fallbackEn);
        }

        /// <summary>Localiza o nome de uma unidade pela chave dinâmica <c>unit.{unitId}</c> para <paramref name="lang"/>.</summary>
        public static string LocalizeUnitName(GameLanguage lang, string unitId, string fallbackPt = null, string fallbackEn = null)
        {
            return LocalizeByPrefix(lang, "unit.", unitId, fallbackPt, fallbackEn);
        }

        /// <summary>Localiza o nome de uma melhoria pela chave dinâmica <c>upg.{upgradeId}</c> no idioma ativo.</summary>
        public static string LocalizeUpgradeName(string upgradeId, string fallbackPt = null, string fallbackEn = null)
        {
            return LocalizeByPrefix(LocalizationCatalog.ActiveLanguage, "upg.", upgradeId, fallbackPt, fallbackEn);
        }

        /// <summary>Localiza o nome de uma melhoria pela chave dinâmica <c>upg.{upgradeId}</c> para <paramref name="lang"/>.</summary>
        public static string LocalizeUpgradeName(GameLanguage lang, string upgradeId, string fallbackPt = null, string fallbackEn = null)
        {
            return LocalizeByPrefix(lang, "upg.", upgradeId, fallbackPt, fallbackEn);
        }

        /// <summary>Localiza o nome de um general pela chave dinâmica <c>general.{generalId}</c> no idioma ativo.</summary>
        public static string LocalizeGeneralName(string generalId, string fallbackPt = null, string fallbackEn = null)
        {
            return LocalizeByPrefix(LocalizationCatalog.ActiveLanguage, "general.", generalId, fallbackPt, fallbackEn);
        }

        /// <summary>Localiza o nome de um general pela chave dinâmica <c>general.{generalId}</c> para <paramref name="lang"/>.</summary>
        public static string LocalizeGeneralName(GameLanguage lang, string generalId, string fallbackPt = null, string fallbackEn = null)
        {
            return LocalizeByPrefix(lang, "general.", generalId, fallbackPt, fallbackEn);
        }

        /// <summary>Localiza o nome de uma habilidade pela chave dinâmica <c>skill.{skillId}</c> no idioma ativo.</summary>
        public static string LocalizeSkillName(string skillId, string fallbackPt = null, string fallbackEn = null)
        {
            return LocalizeByPrefix(LocalizationCatalog.ActiveLanguage, "skill.", skillId, fallbackPt, fallbackEn);
        }

        /// <summary>Localiza o nome de uma habilidade pela chave dinâmica <c>skill.{skillId}</c> para <paramref name="lang"/>.</summary>
        public static string LocalizeSkillName(GameLanguage lang, string skillId, string fallbackPt = null, string fallbackEn = null)
        {
            return LocalizeByPrefix(lang, "skill.", skillId, fallbackPt, fallbackEn);
        }

        /// <summary>Localiza o nome de um módulo da base pela chave dinâmica <c>base_build.module.{moduleId}</c> no idioma ativo.</summary>
        public static string LocalizeBaseModule(string moduleId, string fallbackPt = null, string fallbackEn = null)
        {
            return LocalizeByPrefix(LocalizationCatalog.ActiveLanguage, "base_build.module.", moduleId, fallbackPt, fallbackEn);
        }

        /// <summary>Localiza o nome de um módulo da base pela chave dinâmica <c>base_build.module.{moduleId}</c> para <paramref name="lang"/>.</summary>
        public static string LocalizeBaseModule(GameLanguage lang, string moduleId, string fallbackPt = null, string fallbackEn = null)
        {
            return LocalizeByPrefix(lang, "base_build.module.", moduleId, fallbackPt, fallbackEn);
        }

        private static string LocalizeByPrefix(
            GameLanguage lang,
            string prefix,
            string id,
            string fallbackPt,
            string fallbackEn)
        {
            if (string.IsNullOrWhiteSpace(id))
                return Get(lang, null, fallbackPt, fallbackEn);

            string trimmed = id.Trim();
            string exactKey = trimmed.StartsWith(prefix, StringComparison.OrdinalIgnoreCase)
                ? trimmed
                : prefix + trimmed;

            if (Table.ContainsKey(exactKey))
                return Get(lang, exactKey, fallbackPt, fallbackEn);

            string lowerKey = exactKey.ToLowerInvariant();
            if (!string.Equals(lowerKey, exactKey, StringComparison.Ordinal) && Table.ContainsKey(lowerKey))
                return Get(lang, lowerKey, fallbackPt, fallbackEn);

            return Get(lang, exactKey, fallbackPt, fallbackEn);
        }

        private static string PickFirstNonEmpty(params string[] candidates)
        {
            if (candidates != null)
            {
                for (int i = 0; i < candidates.Length; i++)
                {
                    if (!string.IsNullOrEmpty(candidates[i]))
                        return candidates[i];
                }
            }
            return "?";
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
            var d = new Dictionary<string, string[]>(1536, StringComparer.Ordinal);

            // =========================================================================
            // 1. HUD TOP / BARS / RESOURCES
            // =========================================================================
            Add(d, "res.minerals",
                "Minerals", "Minerais", "Minerais", "矿物", "Minéraux", "Mineralien", "معادن");
            Add(d, "res.metals",
                "Metals", "Metais", "Metais", "金属", "Métaux", "Metalle", "فلزات");
            Add(d, "res.organic",
                "Organic", "Orgânico", "Orgânico", "有机物", "Organique", "Organisch", "مواد عضوية");
            Add(d, "res.supply",
                "Supply", "Suprimento", "Suprimento", "补给", "Ravitaillement", "Versorgung", "إمداد");
            Add(d, "res.power",
                "Power", "Energia", "Energia", "电力", "Énergie", "Energie", "طاقة");
            Add(d, "res.energy",
                "Aether Energy", "Energia Etérica", "Energia Etérica", "以太能量", "Énergie éthérique", "Ätherenergie", "طاقة الأثير");
            Add(d, "res.sovereigns",
                "SOB", "SOB", "SOB", "主权币", "SOB", "SOB", "عملة SOB");

            Add(d, "hud.hero",
                "Hero", "Herói", "Herói", "英雄", "Héros", "Held", "بطل");
            Add(d, "hud.heroes",
                "Heroes", "Heróis", "Heróis", "英雄", "Héros", "Helden", "أبطال");
            Add(d, "hud.group",
                "Group", "Grupo", "Grupo", "编队", "Groupe", "Gruppe", "مجموعة");
            Add(d, "hud.prev",
                "Prev", "Anterior", "Anterior", "上一个", "Préc.", "Zurück", "السابق");
            Add(d, "hud.next",
                "Next", "Próximo", "Seguinte", "下一个", "Suiv.", "Weiter", "التالي");
            Add(d, "hud.free_cam_on",
                "Free Cam: ON", "Câmera Livre: ATIVA", "Câmara Livre: ATIVA", "自由视角：开", "Caméra libre : ACTIVÉE", "Freie Kamera: EIN", "كاميرا حرة: تشغيل");
            Add(d, "hud.free_cam_off",
                "Free Cam: OFF", "Câmera Livre: DESATIVADA", "Câmara Livre: DESATIVADA", "自由视角：关", "Caméra libre : DÉSACTIVÉE", "Freie Kamera: AUS", "كاميرا حرة: إيقاف");
            Add(d, "hud.camera",
                "Camera", "Câmera", "Câmara", "视角", "Caméra", "Kamera", "الكاميرا");
            Add(d, "hud.north",
                "North", "Norte", "Norte", "正北", "Nord", "Norden", "الشمال");
            Add(d, "hud.queue",
                "Queue", "Fila", "Fila", "队列", "File", "Warteschlange", "قائمة الإنتاج");
            Add(d, "hud.rally",
                "Rally", "Ponto de Encontro", "Ponto de Reunião", "集结", "Ralliement", "Sammeln", "تجمع");
            Add(d, "hud.cancel",
                "Cancel", "Cancelar", "Cancelar", "取消", "Annuler", "Abbrechen", "إلغاء");
            Add(d, "hud.refund",
                "Refund", "Reembolso", "Reembolso", "返还", "Remboursement", "Erstattung", "استرداد");
            Add(d, "hud.demolish",
                "Demolish", "Demolir", "Demolir", "拆除", "Démolir", "Abreißen", "هدم");
            Add(d, "hud.idle_workers",
                "Idle Workers", "Operários Ociosos", "Trabalhadores Ociosos", "空闲工人", "Ouvriers inactifs", "Untätige Arbeiter", "عمال خاملون");
            Add(d, "hud.all_army",
                "All Army", "Todo o Exército", "Todo o Exército", "全体部队", "Toute l'armée", "Gesamte Armee", "كامل الجيش");
            Add(d, "hud.selected",
                "Selected", "Selecionados", "Selecionados", "已选中", "Sélectionnés", "Ausgewählt", "محدد");
            Add(d, "hud.units",
                "Units", "Unidades", "Unidades", "单位", "Unités", "Einheiten", "وحدات");
            Add(d, "hud.buildings",
                "Buildings", "Estruturas", "Estruturas", "建筑", "Bâtiments", "Gebäude", "مبانٍ");
            Add(d, "hud.minimap",
                "Minimap", "Minimapa", "Minimapa", "小地图", "Minicarte", "Minikarte", "خريطة مصغرة");
            Add(d, "hud.timer",
                "Battle Time", "Tempo de Batalha", "Tempo de Batalha", "战斗时间", "Temps de bataille", "Kampfzeit", "وقت المعركة");
            Add(d, "hud.wave",
                "Wave", "Onda", "Vaga", "波次", "Vague", "Welle", "موجة");
            Add(d, "hud.wave_countdown",
                "Next wave in {0}s", "Próxima onda em {0}s", "Próxima vaga em {0}s", "下一波：{0}秒后", "Prochaine vague dans {0}s", "Nächste Welle in {0}s", "الموجة التالية خلال {0}ث");
            Add(d, "hud.hp",
                "HP", "Vida", "Vida", "生命值", "PV", "LP", "الصحة");
            Add(d, "hud.mp",
                "MP", "Mana", "Mana", "法力值", "PM", "MP", "المانا");
            Add(d, "hud.armor",
                "Armor", "Armadura", "Armadura", "护甲", "Armure", "Rüstung", "الدرع");
            Add(d, "hud.damage",
                "Damage", "Dano", "Dano", "伤害", "Dégâts", "Schaden", "الضرر");
            Add(d, "hud.range",
                "Range", "Alcance", "Alcance", "射程", "Portée", "Reichweite", "المدى");
            Add(d, "hud.level",
                "Level", "Nível", "Nível", "等级", "Niveau", "Stufe", "المستوى");
            Add(d, "hud.level_fmt",
                "Lv.{0}", "Nv.{0}", "Nv.{0}", "等级 {0}", "Niv.{0}", "St.{0}", "مستوى {0}");
            Add(d, "hud.tier_fmt",
                "Tier {0}", "Nível {0}", "Nível {0}", "阶位 {0}", "Palier {0}", "Rang {0}", "رتبة {0}");
            Add(d, "hud.cost",
                "Cost", "Custo", "Custo", "消耗", "Coût", "Kosten", "التكلفة");
            Add(d, "hud.free_cam",
                "Free Camera", "Câmera Livre", "Câmara Livre", "自由视角", "Caméra libre", "Freie Kamera", "كاميرا حرة");
            Add(d, "hud.rally_set",
                "Rally point set", "Ponto de encontro definido", "Ponto de reunião definido", "已设定集结点", "Point de ralliement défini", "Sammelpunkt festgelegt", "تم تحديد نقطة التجمع");
            Add(d, "hud.queue_full",
                "Production queue is full", "Fila de produção cheia", "Fila de produção cheia", "生产队列已满", "File de production pleine", "Produktionswarteschlange voll", "قائمة الإنتاج ممتلئة");
            Add(d, "hud.status_ok",
                "Ready", "Pronto", "Pronto", "就绪", "Prêt", "Bereit", "جاهز");
            Add(d, "hud.constructing",
                "Constructing", "Construindo", "A construir", "建造中", "Construction", "Im Bau", "قيد البناء");
            Add(d, "hud.training",
                "Training", "Treinando", "A treinar", "训练中", "Entraînement", "Ausbildung", "قيد التدريب");

            // =========================================================================
            // 2. ORDERS / COMMANDS
            // =========================================================================
            Add(d, "cmd.move",
                "Move", "Mover", "Mover", "移动", "Déplacer", "Bewegen", "تحرك");
            Add(d, "cmd.attack",
                "Attack", "Atacar", "Atacar", "攻击", "Attaquer", "Angreifen", "هجوم");
            Add(d, "cmd.attack_move",
                "Attack-Move", "Ataque em Movimento", "Atacar em Movimento", "移动攻击", "Attaque-Déplacement", "Angriff-Bewegung", "هجوم وتحرك");
            Add(d, "cmd.patrol",
                "Patrol", "Patrulhar", "Patrulhar", "巡逻", "Patrouiller", "Patrouillieren", "دورية");
            Add(d, "cmd.stop",
                "Stop", "Parar", "Parar", "停止", "Arrêter", "Stopp", "توقف");
            Add(d, "cmd.hold",
                "Hold Position", "Manter Posição", "Manter Posição", "原地坚守", "Tenir position", "Position halten", "ثبات في الموقع");
            Add(d, "cmd.gather",
                "Gather", "Coletar", "Recolher", "采集", "Récolter", "Sammeln", "جمع");
            Add(d, "cmd.repair",
                "Repair", "Reparar", "Reparar", "维修", "Réparer", "Reparieren", "إصلاح");
            Add(d, "cmd.build",
                "Build", "Construir", "Construir", "建造", "Construire", "Bauen", "بناء");
            Add(d, "cmd.upgrade",
                "Upgrade", "Evoluir", "Melhorar", "升级", "Améliorer", "Verbessern", "ترقية");
            Add(d, "cmd.orbital",
                "Orbital", "Orbital", "Orbital", "轨道", "Orbital", "Orbital", "مداري");
            Add(d, "cmd.siege",
                "Siege", "Cerco", "Cerco", "攻城", "Siège", "Belagerung", "حصار");
            Add(d, "cmd.autocast_on",
                "Autocast: ON", "Auto-Conjurar: ATIVO", "Auto-Conjurar: ATIVO", "自动施法：开", "Lancement auto : ACTIVÉ", "Auto-Wirken: EIN", "إلقاء تلقائي: تشغيل");
            Add(d, "cmd.autocast_off",
                "Autocast: OFF", "Auto-Conjurar: DESATIVADO", "Auto-Conjurar: DESATIVADO", "自动施法：关", "Lancement auto : DÉSACTIVÉ", "Auto-Wirken: AUS", "إلقاء تلقائي: إيقاف");
            Add(d, "cmd.cast",
                "Cast", "Conjurar", "Conjurar", "施法", "Lancer", "Wirken", "إلقاء");
            Add(d, "cmd.train",
                "Train", "Treinar", "Treinar", "训练", "Former", "Ausbilden", "تدريب");
            Add(d, "cmd.back",
                "Back", "Voltar", "Voltar", "返回", "Retour", "Zurück", "رجوع");
            Add(d, "cmd.deploy",
                "Deploy", "Implantar", "Implantar", "部署", "Déployer", "Einsetzen", "نشر");
            Add(d, "cmd.defend",
                "Defend", "Defender", "Defender", "防御", "Défendre", "Verteidigen", "دفاع");
            Add(d, "cmd.research",
                "Research", "Pesquisar", "Investigar", "研究", "Rechercher", "Forschen", "بحث");
            Add(d, "cmd.select_all",
                "Select All", "Selecionar Tudo", "Selecionar Tudo", "全选", "Tout sélectionner", "Alle wählen", "تحديد الكل");
            Add(d, "cmd.cancel_build",
                "Cancel Build", "Cancelar Construção", "Cancelar Construção", "取消建造", "Annuler construction", "Bau abbrechen", "إلغاء البناء");
            Add(d, "cmd.focus_base",
                "Focus Base", "Focar Base", "Focar Base", "聚焦基地", "Centrer base", "Basis fokussieren", "التركيز على القاعدة");

            // =========================================================================
            // 3. MODALS
            // =========================================================================
            Add(d, "modal.victory",
                "VICTORY", "VITÓRIA", "VITÓRIA", "胜利", "VICTOIRE", "SIEG", "انتصار");
            Add(d, "modal.defeat",
                "DEFEAT", "DERROTA", "DERROTA", "失败", "DÉFAITE", "NIEDERLAGE", "هزيمة");
            Add(d, "modal.pause",
                "PAUSED", "PAUSADO", "EM PAUSA", "已暂停", "PAUSE", "PAUSE", "إيقاف مؤقت");
            Add(d, "modal.resume",
                "Resume", "Continuar", "Retomar", "继续", "Reprendre", "Fortsetzen", "متابعة");
            Add(d, "modal.retry",
                "Retry", "Tentar Novamente", "Tentar Novamente", "重试", "Réessayer", "Erneut versuchen", "إعادة المحاولة");
            Add(d, "modal.rematch",
                "Rematch", "Revanche", "Desforra", "再战", "Revanche", "Revanche", "إعادة المواجهة");
            Add(d, "modal.surrender",
                "Surrender", "Render-se", "Render-se", "投降", "Abandonner", "Aufgeben", "استسلام");
            Add(d, "modal.surrender_confirm_title",
                "Confirm Surrender", "Confirmar Rendição", "Confirmar Rendição", "确认投降", "Confirmer l'abandon", "Aufgabe bestätigen", "تأكيد الاستسلام");
            Add(d, "modal.surrender_confirm_body",
                "Are you sure you want to abandon this battle? Progress in this match will be lost.",
                "Tem certeza de que deseja abandonar esta batalha? O progresso desta partida será perdido.",
                "Tem a certeza de que pretende abandonar esta batalha? O progresso desta partida será perdido.",
                "确定要放弃本场战斗吗？当前对局进度将会丢失。",
                "Voulez-vous vraiment abandonner cette bataille ? La progression de la partie sera perdue.",
                "Möchten Sie diese Schlacht wirklich aufgeben? Der Fortschritt dieses Gefechts geht verloren.",
                "هل أنت متأكد أنك تريد الانسحاب من هذه المعركة؟ سيُفقد تقدم هذه الجولة.");
            Add(d, "modal.confirm",
                "Confirm", "Confirmar", "Confirmar", "确认", "Confirmer", "Bestätigen", "تأكيد");
            Add(d, "modal.close",
                "Close", "Fechar", "Fechar", "关闭", "Fermer", "Schließen", "إغلاق");
            Add(d, "modal.return_star_map",
                "Return to Star Map", "Voltar ao Mapa Estelar", "Voltar ao Mapa Estelar", "返回星图", "Retour à la carte stellaire", "Zur Sternenkarte", "العودة إلى خريطة النجوم");
            Add(d, "modal.return_base",
                "Return to Base", "Voltar à Base", "Voltar à Base", "返回基地", "Retour à la base", "Zur Basis zurück", "العودة إلى القاعدة");
            Add(d, "modal.settings",
                "Settings", "Configurações", "Definições", "设置", "Paramètres", "Einstellungen", "الإعدادات");
            Add(d, "modal.audio_mute",
                "Mute Audio", "Silenciar Áudio", "Silenciar Áudio", "静音", "Couper le son", "Ton stummschalten", "كتم الصوت");
            Add(d, "modal.audio_on",
                "Audio: ON", "Áudio: ATIVO", "Áudio: ATIVO", "音频：开", "Audio : ACTIVÉ", "Audio: EIN", "الصوت: تشغيل");
            Add(d, "modal.edge_pan",
                "Edge Pan", "Deslize nas Bordas", "Deslocamento nas Bordas", "边缘滚屏", "Défilement bord", "Randbewegung", "تحريك الحواف");
            Add(d, "modal.cam_speed",
                "Camera Speed", "Velocidade da Câmera", "Velocidade da Câmara", "镜头速度", "Vitesse caméra", "Kamerageschwindigkeit", "سرعة الكاميرا");
            Add(d, "modal.visit_archon_base",
                "Visit Archon Base", "Visitar Base Arconde", "Visitar Base Arconde", "前往执政官基地", "Visiter la base Archonte", "Archon-Basis besuchen", "زيارة قاعدة الأركون");
            Add(d, "modal.briefing",
                "Battle Briefing", "Resumo da Batalha", "Resumo da Batalha", "战前简报", "Briefing tactique", "Einsatzbesprechung", "إيجاز المعركة");
            Add(d, "modal.start_battle",
                "Start Battle", "Iniciar Batalha", "Iniciar Batalha", "开始战斗", "Lancer la bataille", "Schlacht beginnen", "بدء المعركة");
            Add(d, "modal.upgrades",
                "Upgrades", "Melhorias", "Melhorias", "升级项", "Améliorations", "Verbesserungen", "الترقيات");
            Add(d, "modal.already_conquered",
                "Already Conquered", "Já Conquistado", "Já Conquistado", "已征服", "Déjà conquis", "Bereits erobert", "تم الفتح مسبقا");
            Add(d, "modal.skirmish_reward",
                "Skirmish Reward", "Recompensa de Escaramuça", "Recompensa de Escaramuça", "遭遇战奖励", "Récompense d'escarmouche", "Scharmützel-Belohnung", "مكافأة المناوشة");
            Add(d, "modal.orbital_cleared",
                "Orbital Defenses Cleared", "Defesas Orbitais Neutralizadas", "Defesas Orbitais Neutralizadas", "轨道防御已清除", "Défenses orbitales neutralisées", "Orbitale Verteidigung ausgeschaltet", "تم تدمير الدفاعات المدارية");
            Add(d, "modal.under_siege",
                "Under Siege", "Sob Cerco", "Sob Cerco", "被围攻", "Assiégé", "Unter Belagerung", "تحت الحصار");
            Add(d, "modal.ground_battle",
                "Ground Battle", "Batalha Terrestre", "Batalha Terrestre", "地面战斗", "Bataille terrestre", "Bodenschlacht", "معركة برية");
            Add(d, "modal.ready_landing",
                "Ready for Landing", "Pronto para Pouso", "Pronto para Aterragem", "准备登陆", "Prêt pour l'atterrissage", "Bereit zur Landung", "جاهز للهبوط");
            Add(d, "modal.conquered",
                "CONQUERED", "CONQUISTADO", "CONQUISTADO", "已征服", "CONQUIS", "EROBERT", "مفتوح");
            Add(d, "modal.victory_subtitle",
                "The Archon Citadel has fallen. This sector belongs to ANU.",
                "A Cidadela Arconde caiu. Este setor pertence à ANU.",
                "A Cidadela Arconde caiu. Este setor pertence à ANU.",
                "执政官堡垒已陷落，此星区归属ANU。",
                "La citadelle Archonte est tombée. Ce secteur appartient à ANU.",
                "Die Archon-Zitadelle ist gefallen. Dieser Sektor gehört ANU.",
                "سقطت قلعة الأركون. هذا القطاع يتبع الآن لـ ANU.");
            Add(d, "modal.defeat_subtitle",
                "Your command center was destroyed. Regroup and strike again.",
                "Seu centro de comando foi destruído. Reagrupe e ataque novamente.",
                "O seu centro de comando foi destruído. Reagrupe e ataque novamente.",
                "指挥中心已被摧毁，请重整旗鼓再次进攻。",
                "Votre centre de commandement a été détruit. Regroupez-vous et relancez l'assaut.",
                "Ihre Kommandozentrale wurde zerstört. Sammeln Sie sich und greifen Sie erneut an.",
                "دُمّر مركز قيادتك. أعد التجمع وهاجم مجددا.");
            Add(d, "modal.rewards",
                "Rewards", "Recompensas", "Recompensas", "奖励", "Récompenses", "Belohnungen", "المكافآت");
            Add(d, "modal.duration",
                "Duration", "Duração", "Duração", "持续时间", "Durée", "Dauer", "المدة");
            Add(d, "modal.enemy_strength",
                "Enemy Strength", "Força Inimiga", "Força Inimiga", "敌军战力", "Force ennemie", "Feindstärke", "قوة العدو");
            Add(d, "modal.difficulty",
                "Difficulty", "Dificuldade", "Dificuldade", "难度", "Difficulté", "Schwierigkeit", "الصعوبة");
            Add(d, "modal.ok",
                "OK", "OK", "OK", "确定", "OK", "OK", "حسنا");

            // =========================================================================
            // 4. ARCHON BASE
            // =========================================================================
            Add(d, "archon.title",
                "Archon Base", "Base Arconde", "Base Arconde", "执政官基地", "Base Archonte", "Archon-Basis", "قاعدة الأركون");
            Add(d, "archon.war_council",
                "War Council", "Conselho de Guerra", "Conselho de Guerra", "战争议会", "Conseil de guerre", "Kriegsrat", "مجلس الحرب");
            Add(d, "archon.defeated",
                "Defeated", "Derrotado", "Derrotado", "已击败", "Vaincu", "Besiegt", "مهزوم");
            Add(d, "archon.alive",
                "Active", "Ativo", "Ativo", "存活", "Actif", "Aktiv", "حي");
            Add(d, "archon.challenge",
                "Challenge", "Desafiar", "Desafiar", "挑战", "Défier", "Herausfordern", "تحدي");
            Add(d, "archon.starship_dock",
                "Starship Dock", "Doca Estelar", "Doca Estelar", "星舰泊位", "Quai spatial", "Raumschiffdock", "رصيف السفن النجمية");
            Add(d, "archon.dark_extractor",
                "Dark Extractor", "Extrator Sombrio", "Extrator Sombrio", "暗能提取器", "Extracteur sombre", "Dunkelextraktor", "مستخرج الظلام");
            Add(d, "archon.citadel_portal",
                "Citadel Portal", "Portal da Cidadela", "Portal da Cidadela", "堡垒传送门", "Portail de la citadelle", "Zitadellenportal", "بوابة القلعة");
            Add(d, "archon.generals_altar",
                "Generals Altar", "Altar dos Generais", "Altar dos Generais", "将军祭坛", "Autel des généraux", "Altar der Generäle", "مذبح القادة");
            Add(d, "archon.return",
                "Return to Mothership", "Retornar à Nave-Mãe", "Regressar à Nave-Mãe", "返回母舰", "Retourner au vaisseau-mère", "Zum Mutterschiff zurückkehren", "العودة إلى السفينة الأم");
            Add(d, "archon.bonus_claimed",
                "Bonus Claimed", "Bônus Coletado", "Bónus Recolhido", "已领取奖励", "Bonus récupéré", "Bonus erhalten", "تم استلام المكافأة");
            Add(d, "archon.pedestal_cleared",
                "Pedestal Cleared", "Pedestal Purificado", "Pedestal Purificado", "基座已净化", "Piédestal purifié", "Sockel gesäubert", "تم تطهير المنصة");
            Add(d, "archon.generals_remaining",
                "Generals remaining: {0}", "Generais restantes: {0}", "Generais restantes: {0}", "剩余将军：{0}", "Généraux restants : {0}", "Verbleibende Generäle: {0}", "القادة المتبقون: {0}");
            Add(d, "archon.base_mode",
                "Base Mode", "Modo Base", "Modo Base", "基地模式", "Mode base", "Basismodus", "وضع القاعدة");
            Add(d, "archon.citadel_destroyed",
                "Citadel Destroyed", "Cidadela Destruída", "Cidadela Destruída", "堡垒已摧毁", "Citadelle détruite", "Zitadelle zerstört", "تم تدمير القلعة");
            Add(d, "archon.fortress_shield",
                "Fortress Shield", "Escudo da Fortaleza", "Escudo da Fortaleza", "要塞护盾", "Bouclier de forteresse", "Festungsschild", "درع القلعة");

            // =========================================================================
            // 5. SECRET PLANETS
            // =========================================================================
            Add(d, "secret.conquest_gate",
                "Conquest Gate", "Portão de Conquista", "Portão de Conquista", "征服之门", "Porte de conquête", "Eroberungstor", "بوابة الفتح");
            Add(d, "secret.conquered_banner",
                "Secret Planet Conquered", "Planeta Secreto Conquistado", "Planeta Secreto Conquistado", "秘密星球已征服", "Planète secrète conquise", "Geheimplanet erobert", "تم فتح الكوكب السري");
            Add(d, "secret.guardian",
                "Guardian", "Guardião", "Guardião", "守护者", "Gardien", "Wächter", "الحارس");
            Add(d, "secret.relic_claimed",
                "Relic Claimed", "Relíquia Reivindicada", "Relíquia Reclamada", "圣物已获取", "Relique récupérée", "Relikt beansprucht", "تم الحصول على الأثر");
            Add(d, "secret.enter_rts",
                "Enter RTS Battle", "Entrar em Batalha RTS", "Entrar em Batalha RTS", "进入即时战略战斗", "Entrer en bataille RTS", "RTS-Schlacht starten", "دخول معركة الإستراتيجية");
            Add(d, "secret.orbital_portal",
                "Orbital Portal", "Portal Orbital", "Portal Orbital", "轨道传送门", "Portail orbital", "Orbitalportal", "البوابة المدارية");
            Add(d, "secret.altar_interact",
                "Inspect Altar", "Examinar Altar", "Examinar Altar", "查看祭坛", "Examiner l'autel", "Altar prüfen", "فحص المذبح");
            Add(d, "secret.guardian_defeated",
                "Guardian Defeated", "Guardião Derrotado", "Guardião Derrotado", "守护者已被击败", "Gardien vaincu", "Wächter besiegt", "تم هزيمة الحارس");

            // =========================================================================
            // 6. PLANET CONQUEST HUD OVERLAY
            // =========================================================================
            Add(d, "conquest.status_title",
                "Planetary Conquest", "Conquista Planetária", "Conquista Planetária", "行星征服", "Conquête planétaire", "Planeteneroberung", "فتح الكواكب");
            Add(d, "conquest.colonies",
                "Colonies", "Colônias", "Colónias", "殖民地", "Colonies", "Kolonien", "المستعمرات");
            Add(d, "conquest.tributes",
                "Tributes", "Tributos", "Tributos", "贡品", "Tributs", "Tribute", "الجزية");
            Add(d, "conquest.collect",
                "Collect", "Coletar", "Recolher", "收取", "Récupérer", "Einsammeln", "تحصيل");
            Add(d, "conquest.upgrade",
                "Upgrade Colony", "Evoluir Colônia", "Melhorar Colónia", "升级殖民地", "Améliorer colonie", "Kolonie ausbauen", "ترقية المستعمرة");
            Add(d, "conquest.siege_alert",
                "ARCHON SIEGE: Colony under attack!", "CERCO ARCONDE: Colônia sob ataque!", "CERCO ARCONDE: Colónia sob ataque!", "执政官围城：殖民地正遭受攻击！", "SIÈGE ARCHONTE : Colonie attaquée !", "ARCHON-BELAGERUNG: Kolonie wird angegriffen!", "حصار الأركون: المستعمرة تتعرض لهجوم!");
            Add(d, "conquest.archon_fortress",
                "Archon Fortress", "Fortaleza Arconde", "Fortaleza Arconde", "执政官要塞", "Forteresse Archonte", "Archon-Festung", "قلعة الأركون");
            Add(d, "conquest.terra_nova",
                "Terra Nova", "Terra Nova", "Terra Nova", "新地球", "Terra Nova", "Terra Nova", "تيرا نوفا");
            Add(d, "conquest.defend_colony",
                "Defend Colony", "Defender Colônia", "Defender Colónia", "保卫殖民地", "Défendre la colonie", "Kolonie verteidigen", "الدفاع عن المستعمرة");
            Add(d, "conquest.tributes_ready",
                "Tributes ready: +{0} SOB · +{1} Metals · +{2} Minerals",
                "Tributos prontos: +{0} SOB · +{1} Metais · +{2} Minerais",
                "Tributos prontos: +{0} SOB · +{1} Metais · +{2} Minerais",
                "贡品已就绪：+{0} 主权币 · +{1} 金属 · +{2} 矿物",
                "Tributs prêts : +{0} SOB · +{1} Métaux · +{2} Minéraux",
                "Tribute bereit: +{0} SOB · +{1} Metalle · +{2} Mineralien",
                "الجزية جاهزة: +{0} SOB · +{1} فلزات · +{2} معادن");
            Add(d, "conquest.colony_active",
                "Active colony generating resources and SOB automatically.",
                "Colônia ativa gerando recursos e SOB automaticamente.",
                "Colónia ativa a gerar recursos e SOB automaticamente.",
                "殖民地运行中，正在自动产出资源与主权币。",
                "Colonie active produisant des ressources et des SOB automatiquement.",
                "Aktive Kolonie erzeugt automatisch Ressourcen und SOB.",
                "مستعمرة نشطة تولّد الموارد وعملة SOB تلقائيا.");
            Add(d, "conquest.empire_bonus",
                "Empire Bonus", "Bônus de Império", "Bónus de Império", "帝国加成", "Bonus d'empire", "Imperiumsbonus", "مكافأة الإمبراطورية");
            Add(d, "conquest.passive_income",
                "Passive Income", "Renda Passiva", "Rendimento Passivo", "被动收益", "Revenu passif", "Passives Einkommen", "الدخل السلبي");
            Add(d, "conquest.siege_penalty",
                "Tributes at -50% until defended",
                "Tributos em -50% até defender a colônia",
                "Tributos em -50% até defender a colónia",
                "守住之前贡品产出降低50%",
                "Tributs à -50% jusqu'à la défense",
                "Tribute -50% bis zur Verteidigung",
                "الجزية منخفضة بنسبة 50% حتى الدفاع");

            // =========================================================================
            // 7. ERROR & STATUS MESSAGES
            // =========================================================================
            Add(d, "err.insufficient_resources",
                "Insufficient resources.", "Recursos insuficientes.", "Recursos insuficientes.", "资源不足。", "Ressources insuffisantes.", "Nicht genug Ressourcen.", "الموارد غير كافية.");
            Add(d, "err.requires_orbit",
                "Clear orbital defenses first.", "Neutralize as defesas orbitais primeiro.", "Neutralize primeiro as defesas orbitais.", "请先清除轨道防御。", "Neutralisez d'abord les défenses orbitales.", "Zuerst die orbitale Verteidigung ausschalten.", "امسح الدفاعات المدارية أولا.");
            Add(d, "err.level_too_low",
                "Level too low.", "Nível insuficiente.", "Nível insuficiente.", "等级不足。", "Niveau insuffisant.", "Stufe zu niedrig.", "المستوى منخفض جدا.");
            Add(d, "err.max_level",
                "Already at max level.", "Já está no nível máximo.", "Já está no nível máximo.", "已达最高等级。", "Déjà au niveau maximum.", "Bereits maximale Stufe.", "تم بلوغ الحد الأقصى للمستوى.");
            Add(d, "err.no_building",
                "Required building not found.", "Estrutura necessária não encontrada.", "Estrutura necessária não encontrada.", "未找到所需建筑。", "Bâtiment requis introuvable.", "Erforderliches Gebäude fehlt.", "المبنى المطلوب غير موجود.");
            Add(d, "err.blocked_tile",
                "Tile is blocked.", "Espaço bloqueado.", "Espaço bloqueado.", "该地块被阻挡。", "Case bloquée.", "Feld blockiert.", "الموقع مسدود.");
            Add(d, "err.invalid_target",
                "Invalid target.", "Alvo inválido.", "Alvo inválido.", "无效目标。", "Cible invalide.", "Ungültiges Ziel.", "هدف غير صالح.");
            Add(d, "err.insufficient_supply",
                "Insufficient supply. Build more Supply Pillars.", "Suprimento insuficiente. Construa mais Pilares de Suprimento.", "Suprimento insuficiente. Construa mais Pilares de Suprimento.", "补给不足，请建造更多补给柱。", "Ravitaillement insuffisant. Construisez plus de Piliers de Ravitaillement.", "Zu wenig Versorgung. Bauen Sie mehr Versorgungspfeiler.", "الإمداد غير كافٍ. ابنِ المزيد من أعمدة الإمداد.");
            Add(d, "err.cooldown_active",
                "Ability on cooldown.", "Habilidade em recarga.", "Habilidade em recarga.", "技能冷却中。", "Compétence en recharge.", "Fähigkeit lädt ab.", "المهارة قيد التهدئة.");
            Add(d, "err.target_unreachable",
                "Target unreachable.", "Alvo inacessível.", "Alvo inacessível.", "目标无法到达。", "Cible inaccessible.", "Ziel unerreichbar.", "لا يمكن الوصول للهدف.");

            Add(d, "msg.tutorial_build_cc",
                "Build your Command Center to establish the base.",
                "Construa seu Centro de Comando para estabelecer a base.",
                "Construa o seu Centro de Comando para estabelecer a base.",
                "建造指挥中心以建立基地。",
                "Construisez votre centre de commandement pour établir la base.",
                "Bauen Sie Ihre Kommandozentrale, um die Basis zu errichten.",
                "ابنِ مركز القيادة لتأسيس القاعدة.");
            Add(d, "msg.tutorial_gather",
                "Assign workers to gather minerals and metals.",
                "Envie operários para coletar minerais e metais.",
                "Envie trabalhadores para recolher minerais e metais.",
                "指派工人采集矿物和金属。",
                "Affectez des ouvriers à la récolte de minéraux et métaux.",
                "Weisen Sie Arbeiter zum Sammeln von Mineralien und Metallen zu.",
                "كلّف العمال بجمع المعادن والفلزات.");
            Add(d, "msg.tutorial_train",
                "Train combat units to defend and expand.",
                "Treine unidades de combate para defender e expandir.",
                "Treine unidades de combate para defender e expandir.",
                "训练作战单位以防御和扩张。",
                "Formez des unités de combat pour défendre et étendre.",
                "Bilden Sie Kampfeinheiten zur Verteidigung und Expansion aus.",
                "درّب وحدات قتالية للدفاع والتوسع.");
            Add(d, "msg.tutorial_attack",
                "Use Attack-Move to assault the Archon Citadel.",
                "Use Ataque em Movimento para atacar a Cidadela Arconde.",
                "Use Atacar em Movimento para atacar a Cidadela Arconde.",
                "使用移动攻击突袭执政官堡垒。",
                "Utilisez Attaque-Déplacement pour assaillir la citadelle Archonte.",
                "Nutzen Sie Angriff-Bewegung, um die Archon-Zitadelle anzugreifen.",
                "استخدم هجوم وتحرك لاقتحام قلعة الأركون.");
            Add(d, "msg.saved",
                "Progress saved.", "Progresso salvo.", "Progresso guardado.", "进度已保存。", "Progression sauvegardée.", "Fortschritt gespeichert.", "تم حفظ التقدم.");
            Add(d, "msg.offline_mode",
                "Offline mode active.", "Modo offline ativo.", "Modo offline ativo.", "离线模式已开启。", "Mode hors ligne actif.", "Offlinemodus aktiv.", "الوضع دون اتصال نشط.");
            Add(d, "msg.pause_hint",
                "Press ESC to pause or open settings.",
                "Pressione ESC para pausar ou abrir configurações.",
                "Prima ESC para pausar ou abrir definições.",
                "按 ESC 暂停或打开设置。",
                "Appuyez sur ESC pour mettre en pause ou ouvrir les paramètres.",
                "Drücken Sie ESC für Pause oder Einstellungen.",
                "اضغط ESC للإيقاف المؤقت أو فتح الإعدادات.");
            Add(d, "msg.victory_saved",
                "Conquest victory saved to your galactic empire.",
                "Vitória da conquista salva no seu império galáctico.",
                "Vitória da conquista guardada no seu império galáctico.",
                "征服胜利已保存至你的星际帝国。",
                "Victoire de conquête enregistrée dans votre empire galactique.",
                "Eroberungssieg in Ihrem galaktischen Imperium gespeichert.",
                "تم حفظ نصر الفتح في إمبراطوريتك المجرية.");
            Add(d, "msg.colony_upgraded_fmt",
                "Colony upgraded to level {0}.",
                "Colônia evoluída para o nível {0}.",
                "Colónia melhorada para o nível {0}.",
                "殖民地已升级至 {0} 级。",
                "Colonie améliorée au niveau {0}.",
                "Kolonie auf Stufe {0} ausgebaut.",
                "تمت ترقية المستعمرة إلى المستوى {0}.");
            Add(d, "msg.reinforcements_arriving",
                "Reinforcements arriving on the field.",
                "Reforços chegando ao campo de batalha.",
                "Reforços a chegar ao campo de batalha.",
                "援军正在抵达战场。",
                "Des renforts arrivent sur le champ de bataille.",
                "Verstärkung trifft auf dem Schlachtfeld ein.",
                "التعزيزات تصل إلى ساحة المعركة.");
            Add(d, "msg.base_under_attack",
                "Your base is under attack!",
                "Sua base está sob ataque!",
                "A sua base está sob ataque!",
                "你的基地正遭受攻击！",
                "Votre base est attaquée !",
                "Ihre Basis wird angegriffen!",
                "قاعدتك تتعرض لهجوم!");

            PopulateExtended(d);
            PopulateEndScreen(d);

            return d;
        }
    }
}
